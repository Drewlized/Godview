using System;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Automation;
namespace DrewOrbit;
public static partial class Desktop{
    internal static int TabPosition(string text){
        string words=Words(Actions.CommandText(text));
        var m=Regex.Match(words,@"^(?:(?:i want to|let s|can we|please|just|go ahead and) )*(?:(?:bring|pull|activate|switch|change|flip|move|jump|skip|take me|go|open|select|pick|choose|view|show me|click|hit|use|return|head|focus)(?: over| back| up)?(?: to| on| into)? )?(?:my |the )?(?:(first|second|third|fourth|fifth|sixth|seventh|eighth|ninth|tenth|last|leftmost|rightmost|[1-9](?:[0-9]?(?:st|nd|rd|th))?) (?:browser |chrome |folder |explorer )?tab|tab (?:number )?([1-9][0-9]?|one|two|three|four|five|six|seven|eight|nine|ten))(?: from the left| to the front| instead| for me)?$");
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
    internal static int RelativeTab(string raw){
        if(Intent.IsDiscussion(raw))return 0;
        string q=Words(Actions.CommandText(raw));
        var m=Regex.Match(q,@"^(?:(?:please|just|can we|let s|now) )*(?:(?:swap|switch|change|flip|move|go|jump|take me|show me|select|open)(?: over)?(?: to)? )?(?:the |my )?(?:(next|previous|prev|other|left|right|following|prior) )?(?:browser |chrome )?tabs?(?: to the (left|right))?(?: please| for me)?$");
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
        var tabs=Controls(root,ControlType.TabItem).Where(t=>t.Current.IsEnabled&&!t.Current.IsOffscreen&&!t.Current.BoundingRectangle.IsEmpty&&t.Current.BoundingRectangle.Bottom<=limit).OrderBy(t=>t.Current.BoundingRectangle.Left).ToArray();
        var ix=index==-1?tabs.Length-1:index-1;
        if(index is PreviousTab or NextTab or OtherTab){
            var selected=tabs.Select((t,i)=>(t,i)).Where(x=>x.t.GetCurrentPropertyValue(SelectionItemPattern.IsSelectedProperty) is true).ToArray();
            if(selected.Length!=1 || tabs.Length<2)return "I need two visible tabs and one selected tab.";
            if(index==OtherTab && tabs.Length!=2)return "Which tab? I see more than two.";
            ix=(selected[0].i+(index==PreviousTab?-1:1)+tabs.Length)%tabs.Length;
        }
        if(ix<0 || ix>=tabs.Length)return "I can identify "+tabs.Length+" visible tabs in that window.";
        var tab=tabs[ix];var name=TabName(tab.Current.Name);
        var b=tab.Current.BoundingRectangle;
        var p=new System.Drawing.Point((int)(b.Left+b.Width/2),(int)(b.Top+b.Height/2));
        if(!tab.TryGetCurrentPattern(SelectionItemPattern.Pattern,out var pattern))return "The app doesn’t expose that tab for selection.";
        ct.ThrowIfCancellationRequested();
        if(!test && browser){
            idle.RequireUnchanged();before?.Invoke();
            BrowserFocus(h,ct);
            idle.RequireInput(Measure(),false);
            return ActivateTab(h,tab,(SelectionItemPattern)pattern,ct,before,"Showing tab "+(ix+1)+": "+ShortTitle(name)+".");
        }
        if(!test){
            before?.Invoke();
            Focus(h);if(GetAncestor(WindowFromPoint(p),2)!=h)throw Error("The tab is covered.");
            RequireFocus(h);if(!Receives(tab,p))return "The tab is covered.";
            AnnounceIndependent(p,ct);
            before?.Invoke();RequireFocus(h);
            if(GetAncestor(WindowFromPoint(p),2)!=h || !Receives(tab,p))return "The tab is covered.";
        }
        ct.ThrowIfCancellationRequested();
        if(TabName(tab.Current.Name)!=name || tab.Current.BoundingRectangle!=b)return "The tab moved.";
        var item=(SelectionItemPattern)pattern;ct.ThrowIfCancellationRequested();if(!test)RequireFocus(h);item.Select();
        return SpinWait.SpinUntil(()=>item.Current.IsSelected,1300)?"Showing tab "+(ix+1)+": "+ShortTitle(name)+".":"The tab did not switch.";
    }
    static string ActivateTab(nint h,AutomationElement tab,SelectionItemPattern selected,CancellationToken ct,Action? before,string message){
        var idle=Measure();
        var title=TabName(tab.Current.Name);
        var box=tab.Current.BoundingRectangle;
        var key=string.Join(".",tab.GetRuntimeId());
        var p=ActionPoint(tab);
        void Guard(){
            ct.ThrowIfCancellationRequested();RequireFocus(h);idle.RequireUnchanged();before?.Invoke();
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

