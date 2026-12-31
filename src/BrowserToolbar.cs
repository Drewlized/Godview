using System;
using System.Diagnostics;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Automation;

namespace DrewOrbit;

public static partial class Desktop
{
    // These operations belong to the browser. Never resolve them against a
    // button, link, input, or text in the page's accessibility subtree.
    internal static string? ToolbarIntent(string speech,bool proposedReload=false){
        if(string.IsNullOrWhiteSpace(speech) || speech.Length>300 || speech.IndexOfAny(new[]{'"','“','”'})>=0 || Intent.IsDiscussion(speech))return null;
        var s=Words(Actions.CommandText(speech));
        if(Regex.IsMatch(s,@"^(?:refreshing|reloading)\b") && !Regex.IsMatch(Words(speech),@"\bmind\b"))return null;
        s=Regex.Replace(s,@"\b(?:fresh|updated|new|latest) copy of\b","fresh version of");
        if(Regex.IsMatch(s,@"\b(?:no(?! i mean| i meant)|don t|dont|never|not|without|except|avoid|unless|if i|why|how (?:do|can|would|to)|example|pretend|should|would happen|stop|cancel|twice|times|every|periodically|all tabs|other tab|new tab|cache|force|hard refresh|instead of|and then|then|password|pay|submit|buy|install|download|copy|paste|type|write|email|message|quote|say|tell me|search for)\b"))return null;
        s=Regex.Replace(s,@"\b(?:web site|web page|re load|re fresh)\b",m=>m.Value.Replace(" ",""));
        s=Regex.Replace(s,@"\b(?:uh+|um+|er+|like i said|you know)\b *","");
        s=Regex.Replace(s,@"\s+"," ").Trim();
        s=Regex.Replace(s,@"^(?:(?:hey|okay|well|so|just|please|actually|no i mean|no i meant|i mean|i meant|instead|go ahead and|can (?:you|we)|could (?:you|we)|will you|would you|mind|would you mind|do you mind|would it be possible to|help me|i need you to|i want you to|i want to|i d like to|let s|try|maybe|quickly|kindly|(?:this |the )?(?:page|site|website|tab|browser) (?:is |s )?(?:stuck|frozen|stale|out of date|isn t loading|won t load)) )+","");
        s=Regex.Replace(s,@"(?: (?:right now|real quick|one time|one more time|once more|once|again|for me|please|now|thanks|thank you|in (?:this|the same) tab|if you can|instead))+$","");
        s=Regex.Replace(s,@"^(refresh|reload)(?: \1)+\b","$1");
        const string page=@"(?:(?:my|this|that|the|your) )?(?:(?:current|open|active|same|browser|chrome|edge|present) )?(?:page|website|webpage|site|tab|browser)(?: (?:here|i m on|i have open|we re on|i am on|that s open|on the screen))?";
        const string obj=@"(?:it|this|that|this one|that one|"+page+@")";
        if(Regex.IsMatch(s,@"^(?:(?:refresh|reload)(?:ing)?(?: "+obj+@")?|(?:give|do) "+obj+@" (?:a |another )?(?:quick )?(?:refresh|reload)|(?:do|give me) (?:a )?(?:quick )?(?:refresh|reload)(?: (?:of|on|for) "+obj+@")?|(?:hit|press|use|click(?: on)?) (?:the )?(?:browser s |browser |toolbar )?(?:refresh|reload|f5|f 5|control r|ctrl r)(?: button| key| icon)?|(?:get(?: me)?|bring(?: me)?|show me|load|fetch) (?:the |a )?(?:latest|fresh|updated|newest) (?:version|copy) of "+obj+@"|bring "+page+@" up to date)$"))return "reload";
        if(Regex.IsMatch(s,@"^(?:load|open|bring up|pull up) "+obj+@"(?: back up)?$") && Regex.IsMatch(Words(speech),@"\b(?:again|once more|one more time)\b") && Regex.IsMatch(Words(speech),@"\b(?:page|site|website|webpage|tab)\b"))return "reload";
        if(Regex.IsMatch(s,@"^(?:go|take me|move|head|navigate|jump) forward(?: (?:by )?(?:a|one) page| to the next page)?$|^forward (?:a|one) page$"))return "forward";
        if(Regex.IsMatch(s,@"^(?:recarga|recargar|actualiza|actualizar|puedes (?:recargar|actualizar)) (?:la |esta )?(?:página|pagina|pestaña|sitio)(?: web)?(?: por favor)?$"))return "reload";
        // A model can interpret unfamiliar wording. Demand an actionable request
        // and a current-page referent before accepting an inferred browser operation.
        if(proposedReload && Regex.IsMatch(s,@"\b(?:website|webpage|page|site|browser|tab)\b") &&
            Regex.IsMatch(s,@"^(?:get|show|see|fetch|bring|make|load|pull|give|have|update|retry|reopen|reload|refresh|check)\b") &&
            Regex.IsMatch(s,@"\b(?:again|up to date|latest|newer|newest|fresh|refresh|reload|retry|stale|reopen|changed|updated)\b") &&
            !Regex.IsMatch(s,@"\b(?:and|or|settings|version of (?:chrome|edge)|other|another|file|form|button|subscription|saved|login|history|bookmarks|extensions|account)\b"))return "reload";
        return null;
    }

    internal static string ToolbarActionName(string label){
        string s=Words(label);
        if(Regex.IsMatch(s,@"^(?:reload|refresh|actualizar|recargar|recharger|aktualisieren)(?: (?:this |the |current |esta |la )?(?:page|tab|website|página|pestaña|seite))?(?: (?:ctrl r|control r|f5|f 5))?$"))return "reload";
        if(Regex.IsMatch(s,@"^(?:forward|go forward|adelante|avancer|vorwärts)(?: alt right(?: arrow)?)?$"))return "forward";
        if(Regex.IsMatch(s,@"^(?:stop(?: loading)?|cancel loading)(?: this page| page)?(?: esc| escape)?$"))return "busy";
        return "";
    }
    static AutomationElement[] BrowserButtons(nint h,double ceiling,string verb){
        var cache=new CacheRequest();
        foreach(var prop in new[]{AutomationElement.NameProperty,AutomationElement.IsOffscreenProperty,AutomationElement.BoundingRectangleProperty})cache.Add(prop);
        using(cache.Activate()){
            return Controls(AutomationElement.FromHandle(h),ControlType.Button)
                .Where(b=>!b.Cached.IsOffscreen && !b.Cached.BoundingRectangle.IsEmpty &&
                    b.Cached.BoundingRectangle.Bottom<=ceiling && ToolbarActionName(b.Cached.Name??"")==verb).ToArray();
        }
    }
    internal static string ToolbarAction(nint h,string verb,CancellationToken ct,Action guard,Action<string> trace)
    {
        if(verb is not ("reload" or "forward") || !Browser(h))throw Error("Bring the browser tab you want to the front.");
        BrowserFocus(h,ct);
        var idle=Measure();
        var before=FirstPage(h,ct,ReadingPage);
        var original=Val(before);
        var bounds=Bounds(h);
        string tab=CurrentTabKey(h,before);
        if(tab=="")throw Error("I couldn’t identify the active tab. I left the page as it was.");
        var docId=before.GetRuntimeId();
        bool SameDocument(AutomationElement e)=>docId.SequenceEqual(e.GetRuntimeId());
        var top=before.Current.BoundingRectangle.Top;
        var matches=BrowserButtons(h,top,verb);
        if(matches.Length==0 && BrowserButtons(h,top,"busy").Length>0)return "The page is already loading. I didn’t restart it.";
        if(matches.Length>1)throw Error("I found multiple browser controls. I didn’t use a page button.");
        var button=matches.SingleOrDefault();
        void CheckTab(){
            ct.ThrowIfCancellationRequested();
            RequireFocus(h);
            var page=ReadingPage(h);
            if(Bounds(h)!=bounds || !SameDocument(page) || Val(page)!=original || CurrentTabKey(h,page)!=tab)
                throw Error("The page or tab changed. I stopped before acting.");
            idle.RequireUnchanged(); guard();ct.ThrowIfCancellationRequested();
        }
        CheckTab();
        if(button!=null){
            if(!button.Current.IsEnabled)return verb=="forward"?"There’s no next page in this tab’s history.":"Reload is unavailable in this tab.";
            string name=button.Current.Name;
            var rect=button.Current.BoundingRectangle;
            var p=ActionPoint(button);
            void Commit(){
                CheckTab();
                if(!button.Current.IsEnabled || button.Current.IsOffscreen || button.Current.Name!=name ||
                   ToolbarActionName(name)!=verb || button.Current.BoundingRectangle!=rect || rect.Bottom>before.Current.BoundingRectangle.Top ||
                   TopAt(p)!=h || !Receives(button,p))throw Error("The browser control moved or is covered. I stopped.");
                idle.RequireUnchanged();guard();ct.ThrowIfCancellationRequested();
            }
            Commit();
            AnnounceIndependent(p,ct,area:rect);
            if(!AccessibleButton(h,new Item(button,"Button",name,rect),Commit,ct,null)){
                if(!button.TryGetCurrentPattern(InvokePattern.Pattern,out var invoke))throw Error("That browser control can’t be activated.");
                Commit();((InvokePattern)invoke).Invoke();
            }
            trace("toolbar invoked");
        }else{
            // A hidden or localized toolbar must not send us hunting for a page button.
            // F5 only goes to a verified foreground browser with no held modifiers.
            if(verb!="reload")throw Error("I couldn’t find the browser’s Forward control.");
            if(!before.Current.IsEnabled || IsIconic(h))throw Error("This tab isn’t ready to refresh.");
            CheckTab();
            if(GetForegroundWindow()!=h || InputHeld())throw GetForegroundWindow()!=h?new InputTakeoverException(OtherWindow,StopReason.NotInFront):new InputTakeoverException(StopReasons.Held(HeldKey()),StopReason.HeldKey);
            guard();ct.ThrowIfCancellationRequested();
            try{Send(Key(0x74),Key(0x74,2));}
            catch{Send(Key(0x74,2));throw;}
            idle=Measure();
            trace("toolbar shortcut");
        }
        var clock=Stopwatch.StartNew();
        while(clock.ElapsedMilliseconds<6000){
            if(ct.WaitHandle.WaitOne(80))ct.ThrowIfCancellationRequested();
            RequireFocus(h);
            idle.RequireInput(Measure(),true);
            try{
                var page=ReadingPage(h);var url=Val(page);
                if(CurrentTabKey(h,page)!=tab)break;
                if(verb=="reload" ? SameDocument(page) || original!=url : original==url)continue;
                if(string.IsNullOrWhiteSpace(page.Current.Name) || Regex.IsMatch(page.Current.Name,@"(?i)site can.t be reached|privacy error|access denied|page not found|form resubmission"))break;
                if(ct.WaitHandle.WaitOne(115))ct.ThrowIfCancellationRequested();
                var stable=ReadingPage(h);
                if(!Automation.Compare(page,stable) || Val(stable)!=url || CurrentTabKey(h,stable)!=tab ||
                    BrowserButtons(h,stable.Current.BoundingRectangle.Top,"busy").Length>0)continue;
                RequireFocus(h);ct.ThrowIfCancellationRequested();
                trace("toolbar verified");
                return verb=="reload"?"Refreshed the page.":"Went forward one page.";
            }catch(Exception ex)when(ex is ElementNotAvailableException or InvalidOperationException or System.Runtime.InteropServices.COMException){}
        }
        return "I sent the browser request once but couldn’t verify the result. I didn’t repeat it.";
    }
}
public partial class Popup
{
    async Task<string> RunToolbar(string action,nint target,CancellationToken token,int traceId){
        predictions.Reset();
        if(!Desktop.Browser(target))return "Bring the browser you want to the front so I can use its current tab.";
        State(2,action=="reload"?"Refreshing page":"Going forward");
        cancelKey=cancelKey||RegisterHotKey(handle,2,0x4000,27);
        Flow(traceId,"toolbar "+action);
        await TaskCheckpoint(token);
        using var limit=CancellationTokenSource.CreateLinkedTokenSource(token);
        limit.CancelAfter(TimeSpan.FromSeconds(12));
        var deadline=limit.Token;
        var result=await Uncovered(target,deadline,()=>Desktop.ToolbarAction(target,action,deadline,RequireReadyToDispatch,s=>Flow(traceId,s)));
        token.ThrowIfCancellationRequested();
        return result;
    }
}


