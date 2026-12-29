using System;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Automation;
namespace DrewOrbit;
public static partial class Desktop{
    [GeneratedRegex(@"^(?:(?:i want to|let s|can we|please|just|go ahead and) )*" +
        @"(?:(?:bring|pull|activate|switch|change|flip|move|jump|skip|take me|go|open|select|pick|choose|view|show me|click|hit|use|return|head|focus)(?: over| back| up)?(?: to| on| into)? )?" +
        @"(?:my |the )?(?:(first|second|third|fourth|fifth|sixth|seventh|eighth|ninth|tenth|last|leftmost|rightmost|[1-9](?:[0-9]?(?:st|nd|rd|th))?) (?:browser |chrome |folder |explorer )?tab" +
        @"|tab (?:number )?([1-9][0-9]?|one|two|three|four|five|six|seven|eight|nine|ten))" +
        @"(?: from the left| to the front| instead| for me)?$")]
    private static partial Regex OrdinalTabPattern();

    internal static int TabPosition(string text){
        if(!text.Contains("tab",StringComparison.OrdinalIgnoreCase))return 0;
        string words=Words(Actions.CommandText(text));
        var m=OrdinalTabPattern().Match(words);
        if(!m.Success)return 0;
        string n=m.Groups[1].Value+m.Groups[2].Value;
        if(char.IsAsciiDigit(n[0])){
            if(int.TryParse(n,out int number))return number;
            number=int.Parse(n[..^2]);
            string suffix=number is 11 or 12 or 13?"th":(number%10) switch{
                1=>"st",2=>"nd",3=>"rd",_=>"th"
            };
            return n.EndsWith(suffix,StringComparison.Ordinal)?number:0;
        }
        return n switch{"one" or "first" or "leftmost"=>1,"second" or "two"=>2,"third" or "three"=>3,"fourth" or "four"=>4,"fifth" or "five"=>5,"sixth" or "six"=>6,"seventh" or "seven"=>7,"eighth" or "eight"=>8,"ninth" or "nine"=>9,"tenth" or "ten"=>10,"last" or "rightmost"=>-1,_=>0};
    }
    // Keep the same index contract as RunTabWork for searches and follow-ups.
    const int PreviousTab=-2, OtherTab=-3, NextTab=-4;
    [GeneratedRegex(@"^(?:(?:please|just|can we|let s|now) )*" +
        @"(?:(?:swap|switch|change|flip|move|go|jump|take me|show me|select|open)(?: over)?(?: to)? )?" +
        @"(?:the |my )?(?:(next|previous|prev|other|left|right|following|prior) )?(?:browser |chrome )?tabs?" +
        @"(?: to the (left|right))?(?: please| for me)?$")]
    private static partial Regex RelativeTabPattern();

    internal static int RelativeTab(string raw){
        if(!raw.Contains("tab",StringComparison.OrdinalIgnoreCase) || Intent.IsDiscussion(raw))return 0;
        string q=Words(Actions.CommandText(raw));
        var m=RelativeTabPattern().Match(q);
        if(!m.Success)return 0;
        int direction=m.Groups[1].Value switch{
            "left" or "previous" or "prev" or "prior"=>PreviousTab,
            "right" or "next" or "following"=>NextTab,
            "other"=>OtherTab,
            _=>0
        };
        int side=m.Groups[2].Value switch{"left"=>PreviousTab,"right"=>NextTab,_=>0};
        // A bare switch and "other" both need exactly two visible tabs.
        if(direction==OtherTab)return OtherTab;
        if(direction==0 && side==0)
            return Regex.IsMatch(q,@"\b(swap|switch|change|flip) (?:the )?tabs?\b")?OtherTab:0;
        // A no-match here could hand a conflicting command to model navigation.
        if(direction!=0 && side!=0 && direction!=side)
            throw Error("Which tab do you mean, the one to the left or the one to the right?");
        return direction!=0?direction:side;
    }
    internal static string ChooseTab(IntPtr h,int index,CancellationToken ct,bool test=false,Action? before=null){
        ct.ThrowIfCancellationRequested();Check(h);
        var idle=Measure();
        var root=AutomationElement.FromHandle(h);
        var frame=root.Current.BoundingRectangle;
        var doc=Controls(root,ControlType.Document).FirstOrDefault(x=>!x.Current.IsOffscreen);
        bool browser=Browser(h);
        if(browser && doc==null && !test)return "I couldn't separate the browser tabs from the page yet.";
        var limit=browser&&doc!=null?doc.Current.BoundingRectangle.Top:frame.Top+175;
        // One UIA discovery pass. Never renumber a visible disabled tab away.
        var cache=new CacheRequest();
        cache.Add(AutomationElement.BoundingRectangleProperty);
        cache.Add(AutomationElement.IsOffscreenProperty);
        cache.Add(AutomationElement.NameProperty);
        cache.Add(SelectionItemPattern.IsSelectedProperty);
        AutomationElement[] tabs;
        using(cache.Activate()){
            tabs=Controls(root,ControlType.TabItem).Where(t=>!t.Cached.IsOffscreen &&
                !t.Cached.BoundingRectangle.IsEmpty && t.Cached.BoundingRectangle.Bottom<=limit)
                .OrderBy(t=>t.Cached.BoundingRectangle.Left).ToArray();
        }
        var ix=index==-1?tabs.Length-1:index-1;
        var selected=tabs.Where(t=>t.GetCachedPropertyValue(SelectionItemPattern.IsSelectedProperty) is true).Take(2).ToArray();
        bool relative=index is PreviousTab or NextTab or OtherTab;
        if((browser || relative) && selected.Length!=1)return "I need one selected tab.";
        var anchor=selected.Length==1?selected[0]:null;
        if(relative){
            if(tabs.Length<2)return "I need two visible tabs and one selected tab.";
            if(index==OtherTab && tabs.Length!=2)return "Which tab? I see more than two.";
            ix=(Array.IndexOf(tabs,selected[0])+(index==PreviousTab?-1:1)+tabs.Length)%tabs.Length;
        }
        if(ix<0 || ix>=tabs.Length)return "I can identify "+tabs.Length+" visible tabs in that window.";
        var tab=tabs[ix];var name=TabName(tab.Cached.Name);
        var b=tab.Cached.BoundingRectangle;
        if(!tab.Current.IsEnabled)return "That tab is disabled.";
        // A programmatic switch need not change focus, cursor or last input time.
        // Check the original selection after the caller's guard, including at commit.
        void Recheck(){
            before?.Invoke();
            ct.ThrowIfCancellationRequested();
            if(anchor!=null && anchor.GetCurrentPropertyValue(SelectionItemPattern.IsSelectedProperty) is not true)
                throw Error("The tab changed before selection. I stopped.");
        }
        var p=new System.Drawing.Point((int)(b.Left+b.Width/2),(int)(b.Top+b.Height/2));
        if(!tab.TryGetCurrentPattern(SelectionItemPattern.Pattern,out var pattern))return "The app doesn’t expose that tab for selection.";
        ct.ThrowIfCancellationRequested();
        if(!test && browser){
            idle.RequireUnchanged();Recheck();idle.RequireUnchanged();
            BrowserFocus(h,ct);
            idle.RequireInput(Measure(),false);
            return ActivateTab(h,tab,(SelectionItemPattern)pattern,ct,Recheck,"Showing tab "+(ix+1)+": "+ShortTitle(name)+".",(name,b));
        }
        if(!test){
            Recheck();
            Focus(h);if(GetAncestor(WindowFromPoint(p),2)!=h)throw Error("The tab is covered.");
            RequireFocus(h);if(!Receives(tab,p))return "The tab is covered.";
            AnnounceIndependent(p,ct);
            Recheck();RequireFocus(h);
            if(GetAncestor(WindowFromPoint(p),2)!=h || !Receives(tab,p))return "The tab is covered.";
        }
        ct.ThrowIfCancellationRequested();
        if(TabName(tab.Current.Name)!=name || tab.Current.BoundingRectangle!=b)return "The tab moved.";
        var item=(SelectionItemPattern)pattern;ct.ThrowIfCancellationRequested();if(!test)RequireFocus(h);item.Select();
        return SpinWait.SpinUntil(()=>item.Current.IsSelected,1300)?"Showing tab "+(ix+1)+": "+ShortTitle(name)+".":"The tab did not switch.";
    }
    static string ActivateTab(nint h,AutomationElement tab,SelectionItemPattern selected,CancellationToken ct,Action? before,string message,
                              (string Title,System.Windows.Rect Box)? expected=null){
        var idle=Measure();
        var (title,box)=expected??(TabName(tab.Current.Name),tab.Current.BoundingRectangle);
        var key=string.Join(".",tab.GetRuntimeId());
        var p=ActionPoint(tab);
        void Guard(){
            ct.ThrowIfCancellationRequested();RequireFocus(h);idle.RequireUnchanged();before?.Invoke();
            ct.ThrowIfCancellationRequested();RequireFocus(h);
            if(box!=tab.Current.BoundingRectangle || title!=TabName(tab.Current.Name) || tab.Current.IsOffscreen ||
               !tab.Current.IsEnabled || GetAncestor(WindowFromPoint(p),2)!=h || !Receives(tab,p))
                throw Error("The tab moved or is covered. I stopped.");
        }
        Guard();
        if(!selected.Current.IsSelected){
            AnnounceIndependent(p,ct);
            SelectBrowserTab(h,tab,selected,Guard,ct);
        }
        for(int i=0;i<14;i++){
            if(ct.WaitHandle.WaitOne(75))ct.ThrowIfCancellationRequested();
            idle.RequireInput(Measure(),true);RequireFocus(h);
            if(!selected.Current.IsSelected)continue;
            var doc=Controls(AutomationElement.FromHandle(h),ControlType.Document).FirstOrDefault(d=>!d.Current.IsOffscreen);
            if(doc!=null && key==CurrentTabKey(h,doc) && TabName(tab.Current.Name)==title)return message;
        }
        return "I couldn't verify that the requested tab is active.";
    }
    internal static IntPtr BrowserTarget(IntPtr old){
        if(Browser(old)&&!IsIconic(old))return old;
        var under=AtCursorForBrowser();
        if(Browser(under)&&!IsIconic(under))return under;
        var screens=Monitors();
        return Windows().Where(w=>!IsIconic(w)&&Browser(w)).OrderByDescending(w=>Dominant(screens,Bounds(w))?.Primary==true).FirstOrDefault();
    }
    static IntPtr AtCursorForBrowser()=>GetCursorPos(out var pt)?GetAncestor(WindowFromPoint(pt),2):0;
}

