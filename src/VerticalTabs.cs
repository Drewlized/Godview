using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Automation;
namespace DrewOrbit;

// A vertical tab list beside the page, as Edge, Chrome, Brave and Firefox offer. It is used only
// when it is one column and the browser itself says that every tab is in it.
public static partial class Desktop{
    internal enum TabWay{Any,Sideways,Upright}
    // "Left" says nothing in a column, and "below" says nothing in a row. Ask instead of guessing.
    [GeneratedRegex(@"\b(?:left|right|leftmost|rightmost|izquierda|derecha)\b")]
    private static partial Regex SidewaysTabWords();
    [GeneratedRegex(@"^(?:(?:please|just|can we|let s|now) )*(?:" +
        @"(?:switch|change|flip|move|go|jump|skip)(?: over)? (up|down) (?:a|one) (?:browser |chrome )?tab|" +
        @"(?:(?:swap|switch|change|flip|move|go|jump|take me|show me|select|open)(?: over| up| down)?(?: to)? )?" +
        @"(?:the (?:next )?|next |one )(?:browser |chrome )?tab (up|down|above|below)(?: (?:this|it|this one|the current one|that one))?)" +
        @"(?: please| for me)?$")]
    private static partial Regex UprightTabPattern();

    internal static int UprightTab(string words){
        var m=UprightTabPattern().Match(words);
        return !m.Success?0:m.Groups[1].Value+m.Groups[2].Value is "up" or "above"?PreviousTab:NextTab;
    }
    /// <param name="request">Only the part that names the tab, never a title or search text.</param>
    internal static TabWay WayToTab(string request){
        string words=Words(Actions.CommandText(WithoutDisplay(request)));
        return UprightTab(words)!=0?TabWay.Upright:SidewaysTabWords().IsMatch(words)?TabWay.Sideways:TabWay.Any;
    }
    /// <summary>Why the direction doesn't fit this layout, or null when it does.</summary>
    internal static string? WrongWay(TabWay way,bool column)=>
        column && way==TabWay.Sideways?"These tabs are in a vertical list. Do you mean the tab above or the tab below?":
        !column && way==TabWay.Upright?"These tabs are in a row. Do you mean the next tab or the previous tab?":null;

    internal const string HiddenTabs="Some tabs in the vertical list are hidden, so I can’t count them. Say the tab’s title instead.";
    internal const string UnclearColumn="I need one unambiguous, visible column of tabs.";

    // A row above the page keeps its existing route. Anything reaching below the page's top edge is beside it.
    static AutomationElement[] BrowserTabs(IEnumerable<AutomationElement> visible,TabBox page,out bool column){
        static TabBox Box(AutomationElement t)=>BoxOf(t.Cached.BoundingRectangle);
        var tabs=StripTabs(visible,Box,page);
        bool upright=column=tabs.Any(t=>Box(t).Bottom>page.Top);
        return tabs.OrderBy(t=>upright?Box(t).Top:Box(t).Left).ToArray();
    }

    internal static bool VerticalTabs(TabStamp[] column,TabBox page,TabBox frame){
        if(column.Length==0)return false;
        var ids=new HashSet<string>();
        double mid=column[0].Left+column[0].Width/2;
        bool left=column[0].Left+column[0].Width<=page.Left;
        for(int i=0;i<column.Length;i++){
            var t=column[i];
            if(t.Offscreen || t.Id.Length==0 || !ids.Add(t.Id) || !(t.Width>0 && t.Height>0 &&
                t.Left>=frame.Left && t.Left+t.Width<=frame.Right && t.Top>=frame.Top && t.Top+t.Height<=frame.Bottom &&
                t.Left<=mid && mid<t.Left+t.Width && (left?t.Left+t.Width<=page.Left:t.Left>=page.Right)))return false;
            // Pinned tabs often share a row. Then "the third tab" has no certain meaning.
            if(i>0){
                var prior=column[i-1];
                if(prior.Top+prior.Height/2>=t.Top || t.Top+t.Height/2<prior.Top+prior.Height)return false;
            }
        }
        return true;
    }
    // Brave removes scrolled-away tabs from the accessibility tree, so the visible items alone
    // can't prove that the list is complete. The browser's own count can.
    internal static string? ColumnProblem(TabStamp[] column,TabBox page,TabBox frame,bool scrolls){
        if(!VerticalTabs(column,page,frame))return UnclearColumn;
        if(scrolls || column.Any(t=>t.Size>column.Length))return HiddenTabs;
        for(int i=0;i<column.Length;i++)
            if(column[i].Size!=column.Length || column[i].Position!=i+1)return "I couldn’t confirm that the vertical list shows every tab. Say the tab’s title instead.";
        return null;
    }
    static TabStamp ColumnStamp(AutomationElement tab)=>Stamp(tab) with{
        Position=tab.GetCurrentPropertyValue(AutomationElement.PositionInSetProperty) as int? ?? 0,
        Size=tab.GetCurrentPropertyValue(AutomationElement.SizeOfSetProperty) as int? ?? 0};

    /// <summary>The nearest element that holds the whole column. Pinned tabs and groups have their own containers.</summary>
    static AutomationElement? ColumnStrip(AutomationElement anchor,int count,AutomationElement root,AutomationElement page,out bool scrolls){
        scrolls=false;
        var walker=TreeWalker.ControlViewWalker;
        var around=new HashSet<string>();
        for(var e=page;e!=null && !Automation.Compare(e,root);e=walker.GetParent(e))around.Add(string.Join(".",e.GetRuntimeId()));
        AutomationElement? strip=null;
        var parent=walker.GetParent(anchor);
        for(int i=0;parent!=null && i<40 && !Automation.Compare(parent,root);i++,parent=walker.GetParent(parent)){
            // A tab list on a page or in a side panel is not the browser's own.
            if(parent.Current.ControlType==ControlType.Document && !around.Contains(string.Join(".",parent.GetRuntimeId())))return null;
            if(parent.TryGetCurrentPattern(ScrollPattern.Pattern,out var scroll) && !around.Contains(string.Join(".",parent.GetRuntimeId())))
                scrolls|=((ScrollPattern)scroll).Current.VerticallyScrollable;
            if(strip==null && Controls(parent,ControlType.TabItem).Count()>=count)strip=parent;
        }
        return strip;
    }
    static TabStamp[] ReadTabs(AutomationElement strip,bool column)=>
        Controls(strip,ControlType.TabItem).Select(t=>column?ColumnStamp(t):Stamp(t)).ToArray();
}
