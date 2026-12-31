using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Automation;
using System.Windows.Automation.Text;

namespace DrewOrbit;

/// <summary>What GODVIEW may say after an everyday action. "Done" only when the result was seen. Words only.</summary>
internal static class Outcome
{
    internal static string Typed(string? before,string? after)=>before==null || after==null?"Typed, but look at it once: this box hides its text from me.":
        before==after?"I typed it, but I can’t see it in the box. Look before you say it again.":"Typed.";
    internal static string Desktop(bool show,int had,int left,string front)=>
        show?had>0 && left==had?$"I couldn’t show the desktop. {front} is still open.":
            left>0?$"Here’s the desktop, but {front} is still open.":"Here’s the desktop. Say “bring everything back” to undo that.":
        had==0?"All windows are open already.":left==had?"The windows didn’t come back. Say the name of the one you want.":"I brought the windows back.";
    internal static string Print(string app,bool seen)=>seen?$"{app} shows its print window. Nothing prints until you choose Print there.":
        $"I pressed the print keys in {app}, but I didn’t see a print window.";
    internal static string TabClosed(bool seen)=>seen?"Closed the tab.":"I asked for the tab to close, but nothing changed.";
    internal static string Moved(string what,bool seen)=>(what,seen) switch{
        ("new tab",true)=>"Opened a new tab.",("new tab",_)=>"I pressed the new tab keys, but I didn’t see a new tab.",
        ("next tab" or "previous tab",true)=>"Switched to the "+what+".",("next tab" or "previous tab",_)=>"I pressed the "+what+" keys, but the same tab is in front.",
        ("back",true)=>"Went back one page.",("forward",true)=>"Went forward one page.",("back" or "forward",_)=>"I pressed "+what+" once, but the page didn’t change.",
        ("find",true)=>"The find box is open.",("find",_)=>"I pressed the find keys, but I didn’t see the find box.",
        _=>"Pressed "+what+"."};
    /// <summary>The percentage on the browser's own zoom button. It is gone at the ordinary size.</summary>
    internal static int? Percent(string? name)=>name!=null && Regex.Match(name,@"^\D{0,30}\b(\d{2,3})\s?%\D{0,30}$") is {Success:true} m && name.Contains("zoom",StringComparison.OrdinalIgnoreCase)?int.Parse(m.Groups[1].Value):null;
    /// <summary>Null while nothing is seen yet.</summary>
    internal static string? Zoomed(string way,int? before,int? after)=>
        after is int now && now!=before?$"Zoom is {now}%.":way=="zoom reset" && before!=null && after==null?"Zoom is 100%.":null;
}

public static partial class Desktop
{
    static bool Unreadable(Exception e)=>e is (ElementNotAvailableException or InvalidOperationException or COMException or ArgumentException) and not InputTakeoverException;
    static bool Until(Func<bool> seen,int most,CancellationToken ct)
    {
        for(long end=Environment.TickCount64+most;;){
            try{if(seen())return true;}catch(Exception e)when(Unreadable(e)){}
            if(Environment.TickCount64>=end)return false;
            if(ct.WaitHandle.WaitOne(30))ct.ThrowIfCancellationRequested();
        }
    }
    static AutomationElement? Focused(){try{return AutomationElement.FocusedElement;}catch(Exception e)when(Unreadable(e)){return null;}}

    /// <summary>
    /// A page gets every key first and can keep it. In the browser's own address bar it can't, so the keyboard goes there for
    /// the keys of the browser itself. Not on pages such as Google Docs, where these keys belong to the page.
    /// </summary>
    static bool AwayFromPage(nint h,CancellationToken ct,out AutomationElement? was)
    {
        was=null;
        if(!Browser(h) || CommonAction.OwnKeys(Name(h)))return false;
        was=Focused();
        return ToAddress(h,ct);
    }
    // The person was in the page, so typing goes on there.
    static void BackToPage(nint h,AutomationElement? was)
    {
        try{if(was==null || !InBrowser(h,true) || IsAddress(was))return;}catch(Exception e)when(Unreadable(e)){} // Its page is gone.
        try{was!.SetFocus();return;}catch(Exception e)when(Unreadable(e)){}
        try{if(InBrowser(h,true))ReadingPage(h).SetFocus();}catch(Exception e)when(Unreadable(e)){}
    }
    static string PressOutside(KeyRequest key,KeyTarget seen,bool bar,CancellationToken ct,Action guard)=>
        PressKey(key,bar?ReadKeyTarget(seen.Handle):seen,false,ct,()=>{
            guard();
            if(bar && !InBrowser(seen.Handle,true))throw Error("The keyboard left the address bar, so I pressed nothing.");
        });

    internal static string PrintPage(KeyRequest key,KeyTarget seen,CancellationToken ct,Action guard)
    {
        nint h=seen.Handle;
        Focus(h);RequireFocus(h);ct.ThrowIfCancellationRequested();
        bool bar=AwayFromPage(h,ct,out _),browser=Browser(h);
        var start=Focused();string at=Place(start,browser);
        string said=PressOutside(key,seen,bar,ct,guard);
        if(!said.StartsWith("Pressed ",StringComparison.Ordinal))return said;
        int steady=0;
        bool Shown()
        {
            var front=GetForegroundWindow();
            if(!IsWindowEnabled(h) || front!=h && Candidate(front) && Belongs(front,h))return true;
            if(front!=h && !Belongs(front,h)){steady=0;return false;}
            var now=Focused();
            // Its window takes the keyboard. Twice in a row, because it is nowhere for a moment in between.
            steady=now!=null && Place(now,browser) is {Length:>0} place && place!=at && !(bar && IsAddress(now))?steady+1:0;
            return steady>1;
        }
        return Outcome.Print(seen.App,Until(Shown,3000,ct));
    }
    // Any other app can come to the front meanwhile. Windows 11 has a program of its own for the print window.
    static bool Belongs(nint front,nint h)
    {
        GetWindowThreadProcessId(front,out uint pid);GetWindowThreadProcessId(h,out uint own);
        if(pid==own)return true;
        nint up=front;
        for(int i=0;i<4 && up!=0;i++)if((up=RelatedWindow(up,4))==h)return true;
        try{return ProcessName(pid)=="printdialog";}catch(ArgumentException){return false;}
    }
    // In a browser the page counts, not the box in it. A page can move its own cursor.
    static string Place(AutomationElement? a,bool page)
    {
        if(a==null)return "";
        try{
            var found=a;
            if(page)for(var up=a;up!=null;up=TreeWalker.RawViewWalker.GetParent(up))if(up.Current.ControlType==ControlType.Document)found=up;
            return string.Join(".",found.GetRuntimeId());
        }catch(Exception e)when(Unreadable(e)){return "";}
    }

    /// <summary>F11 goes both ways, so it is pressed once.</summary>
    internal static string FullScreen(KeyRequest key,KeyTarget seen,bool leave,CancellationToken ct,Action guard)
    {
        nint h=seen.Handle;
        Focus(h);RequireFocus(h);ct.ThrowIfCancellationRequested();
        bool bar=AwayFromPage(h,ct,out var was);
        try{
            string said=PressOutside(key,seen,bar,ct,guard);
            if(!said.StartsWith("Pressed ",StringComparison.Ordinal))return said;
            return !Until(()=>FillsScreen(h)!=leave,1500,ct)?$"I pressed F11, but {seen.App} didn’t change.":
                leave?seen.App+" is out of full screen.":seen.App+" is in full screen. Say “take "+seen.App+" out of full screen” to go back.";
        }finally{if(bar)BackToPage(h,was);}
    }

    static int? ZoomShown(nint h)
    {
        double top=ReadingPage(h).Current.BoundingRectangle.Top;
        foreach(var b in Controls(AutomationElement.FromHandle(h),ControlType.Button))
            try{if(b.Current.BoundingRectangle.Bottom<=top && Outcome.Percent(b.Current.Name) is int found)return found;}catch(ElementNotAvailableException){}
        return null;
    }
    // The next tab can have the same name, but it is another page.
    static string? PageId(nint h)=>Read(()=>string.Join(".",WebPage(h).GetRuntimeId()));
    static T? Read<T>(Func<T?> look){try{return look();}catch(Exception e)when(Unreadable(e)){return default;}}

    /// <summary>The browser's own mark on the tab in front. An empty new tab has no page to ask, and all of them share one name.</summary>
    static string? FrontTab(nint h)=>Read(()=>{
        foreach(var t in Controls(AutomationElement.FromHandle(h),ControlType.TabItem)){
            if(t.GetCurrentPropertyValue(SelectionItemPattern.IsSelectedProperty) is not true)continue;
            // A page can have tabs of its own.
            bool inside=false;
            for(var up=TreeWalker.RawViewWalker.GetParent(t);up!=null && !inside;up=TreeWalker.RawViewWalker.GetParent(up))inside=up.Current.ControlType==ControlType.Document;
            if(!inside)return string.Join(".",t.GetRuntimeId());
        }
        return null;
    });

    /// <summary>One browser key, and what came of it.</summary>
    internal static string NavigateSeen(nint h,string value,CancellationToken ct)
    {
        if(value is "scroll up" or "scroll down")return NavigateScroll(h,value,ct);
        if(!Browser(h) || value is "page up" or "page down"){Navigate(h,value,ct);return value=="find"?"Pressed Ctrl+F.":Outcome.Moved(value,false);}
        Focus(h);RequireFocus(h);
        string title=Name(h);
        if(value is "next tab" or "previous tab"){Navigate(h,value,ct);return Outcome.Moved(value,Until(()=>Name(h)!=title,900,ct));}
        if(value=="new tab"){
            // A new tab puts the keyboard in the address bar. When it is there already, the tab in front has to be another one.
            bool there=InBrowser(h,true);
            string? tab=there?FrontTab(h):null;
            Navigate(h,value,ct);
            return Outcome.Moved(value,Until(()=>Name(h)!=title || (there?tab!=null && FrontTab(h) is {} now && now!=tab:InBrowser(h,true)),1500,ct));
        }
        string? page=value is "back" or "forward"?Read(()=>Val(ReadingPage(h))):null;
        bool zoom=value.StartsWith("zoom",StringComparison.Ordinal);
        int? size=null;bool readable=false;
        if(zoom)try{size=ZoomShown(h);readable=true;}catch(Exception e)when(Unreadable(e)){}
        bool bar=AwayFromPage(h,ct,out var was);
        bool stay=value=="find";
        try{
            Navigate(h,value,ct);
            if(zoom){
                string? seen=null;
                if(readable)Until(()=>(seen=Outcome.Zoomed(value,size,ZoomShown(h)))!=null,700,ct);
                return seen ?? "Sent the browser "+value+" shortcut.";
            }
            if(value=="find"){
                if(!bar)return "Pressed Ctrl+F.";
                bool open=Until(()=>InBrowser(h,false),1000,ct);stay=open;
                return Outcome.Moved(value,open);
            }
            return Outcome.Moved(value,Until(()=>page!=null?Val(ReadingPage(h)) is {Length:>0} now && now!=page:Name(h)!=title,3000,ct));
        }finally{if(bar && !stay)BackToPage(h,was);}
    }

    /// <summary>The words around the cursor, and the whole box when it is a small one. Null when the app shows neither.</summary>
    static string? BoxText(AutomationElement a,int length)
    {
        try{
            string? found=null;
            // In a browser the value of a whole page is its address.
            if(a.Current.ControlType==ControlType.Edit && a.TryGetCurrentPattern(ValuePattern.Pattern,out var v))found=((ValuePattern)v).Current.Value;
            if(a.TryGetCurrentPattern(TextPattern.Pattern,out var t) && ((TextPattern)t).GetSelection() is {Length:>0} at){
                var near=at[0].Clone();near.MoveEndpointByUnit(TextPatternRangeEndpoint.Start,TextUnit.Character,-(length+40));
                found+="\n"+near.GetText(length+80);
            }
            return found;
        }catch(Exception e)when(Unreadable(e)){return null;}
    }
    static string TypedSeen(AutomationElement a,string? before,int length,CancellationToken ct)
    {
        string? after=before;
        if(before!=null)Until(()=>(after=BoxText(a,length))!=before,700,ct);
        return Outcome.Typed(before,after);
    }

    // Windows that the person can minimize. Overlays and small tool windows stay out of it.
    static nint[] Minimizable(bool minimized)=>Windows().Where(h=>IsIconic(h)==minimized && (NativeStyle(h,-16)&0x20000)!=0).ToArray();
    internal static async Task<string> DesktopSeen(bool show,Action act,CancellationToken ct)
    {
        var had=Minimizable(!show);
        act();
        nint[] left=had;
        for(int i=0;i<25;i++){
            left=had.Where(h=>IsWindowVisible(h) && IsIconic(h)!=show).ToArray();
            if(show?left.Length==0:left.Length<had.Length)break;
            await Task.Delay(40,ct);
        }
        return Outcome.Desktop(show,had.Length,left.Length,left.Length>0?ShortTitle(Name(left[0])):"");
    }
}
