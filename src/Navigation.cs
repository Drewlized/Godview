using System;
using System.Linq;
using System.Threading;
using System.Text.RegularExpressions;
using System.Windows.Automation;
using System.Drawing;
namespace DrewOrbit;
public static partial class Desktop {
    internal static string? NavigationGoal(string q,string title){
        var text=Words(Actions.CommandText(q));
        if(Regex.IsMatch(text,@"^(?:go back(?: one page| a page| to (?:the )?(?:last|previous) page)?|go to the previous page|back|previous page|return to (?:the )?(?:results|previous page)|take me back|back to (?:the )?results)(?: please| again)?$"))return "back";
        if(!Regex.IsMatch(title,"(?i)google search") || Regex.IsMatch(text,@"\b(?:do not|don t|never|why|how|if|except|and then|should|what|instead of)\b"))return null;
        if(!Regex.IsMatch(text,@"^(?:(?:open|show|click|try|choose|let s try|take me to|follow|visit|pick|go to|the|on|please|first|one|facebook|google play|wikipedia|links?|results?|for|from|right there|at|bottom|there|that|app|store|actually|no|i meant|me|in)(?: |$))+$"))return null;
        if(text.Contains("google play"))return "play.google.com";
        if(text.Contains("wikipedia"))return "wikipedia.org";
        if(text.Contains("facebook") && title.Contains("facebook",StringComparison.OrdinalIgnoreCase))return "facebook.com";
        return text.Contains("first")?"first":text.Contains("bottom")?"bottom":null;
    }
    internal static bool Domain(string host,string domain)=>host==domain||host.EndsWith("."+domain,StringComparison.OrdinalIgnoreCase);
    // The window a request named by its display, and the app in front when it was asked.
    // It may bring that one window forward once. Other work never sees it.
    internal sealed class NamedTarget(IntPtr window,IntPtr front){
        internal IntPtr Window=>window;
        internal IntPtr Front=>front; // 0 when Orbit itself was in front.
        internal bool Used;
    }
    internal static readonly AsyncLocal<NamedTarget?> DisplayTarget=new();
    internal static NamedTarget? NameTarget(string q,IntPtr target){
        if(AtPointer(q) || RequestedMonitor(q)==null)return null;
        var front=GetForegroundWindow();
        GetWindowThreadProcessId(front,out uint owner);
        return new(target,owner==Environment.ProcessId?0:front);
    }
    // Never while the person types or clicks, and never after they switched to another app.
    internal static bool BringForward(bool sameFront,bool minimized,bool held,uint sinceInput)=>
        sameFront && !minimized && !held && sinceInput>=700;
    internal static void BrowserFocus(IntPtr h,CancellationToken ct,Action<string>? log=null){
        ct.ThrowIfCancellationRequested();
        NamedTarget? named=null;
        if(GetForegroundWindow()!=h){
            var foreground=GetForegroundWindow();
            GetWindowThreadProcessId(foreground,out uint owner);
            log?.Invoke("focus wait "+(owner==Environment.ProcessId?"Godview":foreground==0?"transition":"other window"));
            if(owner==Environment.ProcessId && !IsIconic(h))SetForegroundWindow(h);
            named=DisplayTarget.Value is {Used:false} request && request.Window==h?request:null;
            for(int i=0;i<24&&GetForegroundWindow()!=h;i++){
                if(named is {Used:false}){
                    var now=Measure();
                    if(BringForward(named.Front==0 || now.Window==named.Front,IsIconic(h),InputHeld(),unchecked((uint)Environment.TickCount-now.At))){
                        named.Used=true;i=Math.Min(i,14);
                        log?.Invoke("focus requested for the named display");SetForegroundWindow(h);
                    }
                }
                ct.WaitHandle.WaitOne(50);ct.ThrowIfCancellationRequested();
            }
        }
        if(named!=null && GetForegroundWindow()!=h)throw named.Used
            ?new InputTakeoverException("Windows kept another app in front. Click the browser on that display once, then ask again.",StopReason.WindowsRefused)
            :new InputTakeoverException("You’re using another app, so I left it in front. Ask again when you’re ready.",StopReason.NotInFront);
        RequireFocus(h);log?.Invoke("focus verified");
    }
    internal static string FollowResult(IntPtr h,string goal,CancellationToken ct,Action<string>? log=null,bool fixture=false,PageStep? recovery=null,Action<PageStep>? record=null,bool plainBack=false){
        ct.ThrowIfCancellationRequested();
        AutomationElement Here()=>goal=="back"?ReadingPage(h):WebPage(h);
        var initial=FirstPage(h,ct,_=>Here());string original=Val(initial);
        if(!fixture)BrowserFocus(h,ct,log);
        var bounds=Bounds(h);
        var currentUrl=new Uri(original);
        var tabKey=fixture || (record==null && recovery==null)?"":CurrentTabKey(h,initial);
        bool StillCurrent()=>recovery==null || goal=="back" && !fixture && recovery.Matches(h,Check(h),CurrentTabKey(h,Here()),Val(Here()),Environment.TickCount64);
        // "Go back" still means the browser's Back after the saved step expires. "Undo that" does not.
        if(plainBack && !StillCurrent())recovery=null;
        if(!StillCurrent())throw Error("The page or tab changed. I left it alone.");
        var page=initial;
        AutomationElement? target=null;
        Uri? expected=null;string intendedHost="";
        if(goal=="back"){
            var ceiling=page.Current.BoundingRectangle.Top;
            target=Controls(AutomationElement.FromHandle(h),ControlType.Button).FirstOrDefault(a=>!a.Current.IsOffscreen && a.Current.IsEnabled && a.Current.BoundingRectangle.Bottom<=ceiling && Regex.IsMatch(a.Current.Name,"(?i)^back(?:$| |,)"));
        }else{
            if(!Domain(currentUrl.Host,"google.com")||currentUrl.AbsolutePath!="/search")throw Error("Please bring the Google results into view.");
            for(int attempt=0;attempt<3;attempt++){
                ct.ThrowIfCancellationRequested();
                page=Here();
                if(Val(page)!=original || Bounds(h)!=bounds)throw Error("The browser moved or changed pages.");
                var area=page.Current.BoundingRectangle;
                var cache=new CacheRequest();
                foreach(var prop in new[]{AutomationElement.NameProperty,AutomationElement.IsOffscreenProperty,AutomationElement.BoundingRectangleProperty,ValuePattern.ValueProperty})cache.Add(prop);
                AutomationElement[] links;
                using(cache.Activate())links=Controls(page,ControlType.Hyperlink);
                string DestinationHost(AutomationElement element,string? raw){
                    if(!Uri.TryCreate(raw,UriKind.Absolute,out var u)||u.Scheme!="https")return "";
                    if(u.Host=="www.google.com" && u.AbsolutePath=="/goto"){
                        var match=Regex.Match(element.Cached.Name,@"https?://([\w.-]+)");
                        return match.Groups[1].Value;
                    }
                    return Domain(u.Host,"google.com") && u.Host!="play.google.com"?"":u.Host;
                }
                var candidates=links.Select(a=>(a,r:a.Cached.BoundingRectangle,url:a.GetCachedPropertyValue(ValuePattern.ValueProperty,true) as string))
                    .Where(x=>DestinationHost(x.a,x.url)!="")
                    .Where(x=>x.r.Height>=32 && x.r.Width>=90 && !Regex.IsMatch(x.a.Cached.Name,@"(?i)\b(?:ad|sponsored|donate|buy|checkout|download|unsubscribe|remove|delete)\b") &&
                     (goal is "first" or "bottom" || Domain(DestinationHost(x.a,x.url),goal)))
                    .OrderBy(x=>x.r.Top).ThenBy(x=>x.r.Left).ToArray();
                var inside=candidates.Where(x=>!x.a.Cached.IsOffscreen && area.Contains(x.r.Left+x.r.Width/2,x.r.Top+x.r.Height/2)).ToArray();
                log?.Invoke($"observation candidates={candidates.Length} visible={inside.Length}");
                if(inside.Length>0){
                    var match=goal=="bottom"?inside[^1]:inside[0];expected=new Uri(match.url!);intendedHost=DestinationHost(match.a,match.url);target=match.a;break;
                }
                if(goal=="bottom"||candidates.Length==0||!candidates[0].a.TryGetCurrentPattern(ScrollItemPattern.Pattern,out var scroll))break;
                if(!fixture)RequireFocus(h);
                ((ScrollItemPattern)scroll).ScrollIntoView();ct.WaitHandle.WaitOne(380);
            }
        }
        if(target==null && goal=="back")throw Error("There is no available browser Back button. I left the page alone.");
        if(target==null)throw Error("I couldn't identify that result. Which visible link do you mean?");
        var rect=target.Current.BoundingRectangle;var name=target.Current.Name;
        Point pt=new((int)(rect.Left+rect.Width/2),(int)(rect.Top+rect.Height/2));
        if(!fixture){
            RequireFocus(h);pt=ActionPoint(target);
            if(TopAt(pt)!=h)throw Error(Covering(h,pt,"That result"));
            RequireFocus(h);
        }
        if(Bounds(h)!=bounds || Val(page)!=original || target.Current.BoundingRectangle!=rect || target.Current.IsOffscreen || target.Current.Name!=name || expected!=null && Val(target)!=expected.OriginalString)throw Error("The target changed before the click.");
        ct.ThrowIfCancellationRequested();
        if(!fixture){RequireFocus(h);if(!Receives(target,pt) || TopAt(pt)!=h)throw Error("The browser target moved or is covered.");AnnounceIndependent(pt,ct,area:rect);}
        log?.Invoke($"dispatch {pt} host={expected?.Host??"back"}");
        if(!fixture){
            RequireFocus(h);
            if(!StillCurrent() || Bounds(h)!=bounds || Val(Here())!=original ||
               !target.Current.IsEnabled || target.Current.Name!=name || target.Current.BoundingRectangle!=rect ||
               expected!=null && Val(target)!=expected.OriginalString || !Receives(target,pt) || TopAt(pt)!=h)
                throw Error("The browser target changed. I stopped.");
            RequireFocus(h);
        }
        ct.ThrowIfCancellationRequested();
        void CheckBack(){
            ct.ThrowIfCancellationRequested();
            if(!fixture)RequireFocus(h);
            if(!StillCurrent() || !target.Current.IsEnabled || target.Current.Name!=name || target.Current.BoundingRectangle!=rect ||
               Val(Here())!=original || !Receives(target,pt) || TopAt(pt)!=h)
                throw Error("Back is no longer available on this page.");
        }
        if(goal!="back" || !AccessibleButton(h,new Item(target,"Button",name,rect),CheckBack,ct,null))Press(target);
        for(int n=0;n<65;n++){
            ct.WaitHandle.WaitOne(160);ct.ThrowIfCancellationRequested();
            if(!fixture)RequireFocus(h);
            try{
                var after=Here();var url=Val(after);
                if(url==original || string.IsNullOrWhiteSpace(after.Current.Name))continue;
                var u=new Uri(url);
                if(expected!=null && (u.Host!=intendedHost || expected.Host==intendedHost && u.AbsolutePath.TrimEnd('/')!=expected.AbsolutePath.TrimEnd('/')))continue;
                if(Regex.IsMatch(after.Current.Name,"(?i)site can.t be reached|privacy error|access denied"))break;
                if(!fixture){
                    if(Bounds(h)!=bounds || (tabKey!="" && CurrentTabKey(h,after)!=tabKey))continue;
                    try{
                        var snap=CaptureMoment(h);
                        if(Val(after)!=url || snap.Area!=bounds)continue;
                        log?.Invoke($"fresh frame age={Environment.TickCount64-snap.At}ms");
                    }catch(InvalidOperationException) when(goal=="back" && tabKey!=""){
                        if(ct.WaitHandle.WaitOne(175))ct.ThrowIfCancellationRequested();
                        RequireFocus(h);
                        var refreshed=Here();
                        if(Val(refreshed)!=url || CurrentTabKey(h,refreshed)!=tabKey || Bounds(h)!=bounds)continue;
                        log?.Invoke("Back verified by stable URL and selected tab. Image unavailable.");
                    }
                }
                if(recovery!=null && (url!=recovery.Before || CurrentTabKey(h,after)!=recovery.Tab))continue;
                ct.ThrowIfCancellationRequested();
                if(recovery?.LinkSet!=null)
                    record?.Invoke(recovery with{Before=original,After=url,Time=Environment.TickCount64});
                if(expected!=null && tabKey!="" && CurrentTabKey(h,after)==tabKey)
                    record?.Invoke(new PageStep(h,Check(h),tabKey,original,url,Environment.TickCount64));
                log?.Invoke("verified "+u.Host);
                return "Showing "+ShortTitle(after.Current.Name)+".";
            }catch(ElementNotAvailableException){}catch(InvalidOperationException){}
        }
        throw Error(goal=="back"?"I sent Back once but could not verify a page change. I did not retry.":"I could not verify the destination.");
    }
}

