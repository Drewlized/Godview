using System;
using System.Linq;
using System.Threading;
using System.Text.RegularExpressions;
using System.Windows.Automation;
namespace DrewOrbit;
public static partial class Desktop{
    internal sealed record TabTask(string Title,int Index,string? Query,bool Submit);
    internal static TabTask? TabWork(string speech){
        if(Intent.IsDiscussion(speech))return null;
        string q=Actions.CommandText(speech);
        var task=Regex.Match(q,@"(?i)^(.{2,96}?\btab\b.{0,70}?)\s*,?\s+(?:and then|then|and)\s+(?:please )?(search(?: there| that page| that site)?(?: for)?|look up|find|type|enter)\s+(.{1,150})$");
        string lead=(task.Success?task.Groups[1].Value:q).TrimEnd(' ', ',').ToLowerInvariant();
        if(Regex.IsMatch(lead,@"\b(?:new|not|never|close|delete|cancel|folder|explorer|notepad|instead)\b"))return null;
        int index=TabPosition(lead);if(index==0)index=RelativeTab(lead);
        string title=index==0?TabGoal(lead)??"":"";
        if(title=="" && (index==0 || !task.Success))return null;
        if(!task.Success)return new(title,0,null,false);
        string term=Regex.Replace(task.Groups[3].Value,@"(?i) (?:in|into) (?:the |its )?search (?:box|field|bar)$","").Trim();
        if(term=="" || Sensitive(term) || Regex.IsMatch(term,@"(?i)\b(?:then|and (?:click|open|send|press|submit|buy|delete|type)|password|secret|token|clipboard|passcode|private)\b|[\p{Cc}\p{Cf}@]|\d{5}"))return null;
        return new(title,index,term,!Regex.IsMatch(task.Groups[2].Value,"(?i)^(type|enter)$"));
    }
    internal static string RunTabWork(IntPtr h,TabTask task,CancellationToken ct,Action? before=null,Action<Action>? verified=null){
        BrowserFocus(h,ct);
        var idle=Measure();
        var root=AutomationElement.FromHandle(h);
        var old=WebPage(h);
        var top=old.Current.BoundingRectangle.Top;
        var frame=root.Current.BoundingRectangle;
        var cache=tabProperties??=CreateTabProperties();
        AutomationElement[] tabs;
        using(cache.Activate()){
            tabs=Controls(root,ControlType.TabItem).Where(t=>!t.Cached.IsOffscreen &&
                !t.Cached.BoundingRectangle.IsEmpty && t.Cached.BoundingRectangle.Bottom<=top)
                .OrderBy(t=>t.Cached.BoundingRectangle.Left).ToArray();
        }
        var row=tabs.Select(Stamp).ToArray();
        if(!SupportedTabDirection(NativeStyle(h,-20)) || !HorizontalTabs(row,frame.Left,frame.Right,top) ||
           row.Count(t=>t.Selected)!=1)return "I need one complete tab row with a single selection.";
        int selected=Array.FindIndex(row,t=>t.Selected);
        var strip=TreeWalker.ControlViewWalker.GetParent(tabs[selected]);
        if(strip==null)return "I couldn't identify the tab strip.";
        string originalUrl=Val(old);
        void CheckRow(int active){
            ct.ThrowIfCancellationRequested();
            using(cache.Activate()){
                var current=Controls(strip,ControlType.TabItem).Select(Stamp).ToArray();
                if(!SupportedTabDirection(NativeStyle(h,-20)) || current.Length!=row.Length ||
                    current.Where((item,i)=>item!=(row[i] with { Selected=i==active })).Any())
                    throw Error("The tab strip changed. I stopped.");
            }
            ct.ThrowIfCancellationRequested();
        }
        int ix=TabSlot(task.Index,tabs.Length,selected);
        if(task.Index==0){
            var wanted=Words(task.Title);
            var matches=tabs.Where(t=>(" "+Words(TabName(t.Cached.Name))+" ").Contains(" "+wanted+" ")).ToArray();
            var exact=matches.Where(t=>Words(TabName(t.Cached.Name))==wanted).ToArray();
            if(exact.Length==1)matches=exact;
            if(matches.Length!=1)return matches.Length==0?"I cannot find that tab in this browser window.":"More than one tab matches. Which one?";
            ix=Array.IndexOf(tabs,matches[0]);
        }
        if(ix<0||ix>=tabs.Length)return "That tab is not visible.";
        var tab=tabs[ix];
        if(!tab.Current.IsEnabled)return "That tab is disabled. I stopped.";
        var name=row[ix].Title;
        if(!tab.TryGetCurrentPattern(SelectionItemPattern.Pattern,out var pattern))return "This tab cannot be selected directly.";
        var pick=(SelectionItemPattern)pattern;
        void Guard(){ct.ThrowIfCancellationRequested();idle.RequireUnchanged();RequireFocus(h);before?.Invoke();ct.ThrowIfCancellationRequested();idle.RequireUnchanged();RequireFocus(h);}
        var key=string.Join(".",tab.GetRuntimeId());
        Guard();
        CheckRow(selected);
        if(!Automation.Compare(old,WebPage(h)) || Val(old)!=originalUrl)throw Error("The original page changed.");
        if(!pick.Current.IsSelected){
            var p=ActionPoint(tab);
            if(!tab.Current.IsEnabled || tab.Current.IsOffscreen || TabName(tab.Current.Name)!=name ||
               tab.Current.BoundingRectangle.Bottom>top || GetAncestor(WindowFromPoint(p),2)!=h || !Receives(tab,p))
                return "The tab is covered or moved. I stopped.";
            AnnounceIndependent(p,ct);
            void Stable(){
                Guard();CheckRow(selected);
                if(Val(old)!=originalUrl || !tab.Current.IsEnabled || tab.Current.IsOffscreen || TabName(tab.Current.Name)!=name ||
                    tab.Current.BoundingRectangle.Bottom>top || GetAncestor(WindowFromPoint(p),2)!=h ||
                    !Receives(tab,p) || !Automation.Compare(old,WebPage(h)))throw Error("The tab changed. I stopped.");
            }
            SelectBrowserTab(h,tab,pick,Stable,ct);
        }
        for(int i=0;i<18;i++){
            if(ct.WaitHandle.WaitOne(100))ct.ThrowIfCancellationRequested();
            Guard();
            if(!pick.Current.IsSelected || TabName(tab.Current.Name)!=name)continue;
            AutomationElement page;
            try{page=WebPage(h);}catch(InvalidOperationException){continue;}
            if(ix!=selected && Automation.Compare(page,old))continue;
            if(CurrentTabKey(h,page)!=key || !Name(h).Contains(name,StringComparison.OrdinalIgnoreCase))continue;
            var url=Val(page);
            void Recheck(){
                Guard();
                CheckRow(ix);
                var now=WebPage(h);
                if(!pick.Current.IsSelected || !Automation.Compare(page,now) || Val(now)!=url || CurrentTabKey(h,now)!=key)
                    throw Error("The tab or page changed. I stopped.");
            }
            if(task.Query==null){
                if(ct.WaitHandle.WaitOne(100))ct.ThrowIfCancellationRequested();
                Recheck();
                if(BrowserButtons(h,page.Current.BoundingRectangle.Top,"busy").Length>0)continue;
                verified?.Invoke(Recheck);
                return "Showing "+ShortTitle(name)+".";
            }
            Recheck();
            return InPage(h,task.Query,ct,task.Submit,Recheck);
        }
        return "I couldn't verify the requested tab. I stopped there.";
    }
    static void SelectBrowserTab(nint h,AutomationElement tab,SelectionItemPattern pick,Action guard,CancellationToken ct){
        // ROLE_SYSTEM_PAGETAB is distinct from a tab's close button. Fall
        // back to UIA only if the faster bridge never dispatched an action.
        string title=tab.Current.Name;
        var box=tab.Current.BoundingRectangle;
        void Commit(){
            guard();ct.ThrowIfCancellationRequested();
            if(tab.Current.Name!=title || tab.Current.BoundingRectangle!=box || !tab.Current.IsEnabled ||
               tab.Current.IsOffscreen || pick.Current.IsSelected)throw Error("The tab changed before selection.");
        }
        Commit();
        if(title.Length>0 && AccessibleActivation(h,new Item(tab,"TabItem",title,box),37,Commit,ct,null))return;
        Commit();ct.ThrowIfCancellationRequested();pick.Select();
    }
}
