using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Windows.Automation;

namespace DrewOrbit;

public static partial class Desktop
{
    /// <summary>
    /// Shows every tab of one browser window for a moment and reads its title and address, because a browser only tells the
    /// address of the tab in front. Then the first tab is in front again. Any key or click of the person ends it.
    /// </summary>
    internal static (OpenTab[] Tabs,string? Problem) CollectTabs(nint h,CancellationToken ct,Action before,Action<int> tell)
    {
        const int most=60;
        BrowserFocus(h,ct);
        var idle=Measure();
        AutomationElement? field=null;
        try{field=AutomationElement.FocusedElement;if(field!=null && !InWindow(h,field))field=null;}catch(ElementNotAvailableException){}
        var first=FirstPage(h,ct,TabPage);string home=CurrentTabKey(h,first)??"";
        var start=Controls(AutomationElement.FromHandle(h),ControlType.TabItem).FirstOrDefault(t=>string.Join(".",t.GetRuntimeId())==home);
        if(home=="" || start==null)return ([],"I couldn’t tell which tab is in front, so I left the tabs alone.");
        var tabs=new List<OpenTab>();string? problem=null;
        void Same(){ct.ThrowIfCancellationRequested();idle.RequireInput(Measure(),true);before();}
        try{
            for(int i=1;i<=most;i++){
                Same();tell(i);
                string title="",url="";bool here=false;
                string said=RunTabWork(h,new("",i,null,false),ct,before,recheck=>{
                    var page=TabPage(h);url=Val(page);title=page.Current.Name??"";here=CurrentTabKey(h,page)==home;recheck();});
                if(said=="That tab is not visible.")break;
                if(said.StartsWith("Showing ",StringComparison.Ordinal)){
                    if(title=="")title=said["Showing ".Length..].TrimEnd('.');
                    tabs.Add(new(title,url,TabLinksRequest.Kept(url)??"",here));
                    continue;
                }
                // A page that never stops loading must not end the list.
                if(said.StartsWith("I couldn't verify",StringComparison.Ordinal)){tabs.Add(new("tab "+i,"","it didn’t finish loading"));continue;}
                problem=said;break;
            }
        }finally{
            // Back where the person was, unless they have taken over.
            if(!ct.IsCancellationRequested && GetForegroundWindow()==h && !InputHeld() && idle.SameInput(Measure())){
                try{
                    if(start.TryGetCurrentPattern(SelectionItemPattern.Pattern,out var p) && !((SelectionItemPattern)p).Current.IsSelected)ActivateTab(h,start,(SelectionItemPattern)p,ct,null,"");
                    // The cursor goes back into the draft, if it was in one.
                    if(field!=null && field.Current.IsKeyboardFocusable && !Automation.Compare(field,AutomationElement.FocusedElement))field.SetFocus();
                }catch(Exception e) when(e is ElementNotAvailableException or InvalidOperationException or System.Runtime.InteropServices.COMException){problem??="I couldn’t get back to your first tab.";}
            }
        }
        return (tabs.ToArray(),problem);
    }
    /// <summary>The browser window that is meant: the one in front, or the next one behind it.</summary>
    internal static nint TabsWindow(nint front)=>Browser(front)?front:Windows().FirstOrDefault(w=>!IsIconic(w) && Browser(w));
    internal static bool InTextBox(nint h,CancellationToken ct)
    {
        try{return InsertFocused(h,"",ct,true);}catch(Exception e) when(e is ElementNotAvailableException or InvalidOperationException or System.Runtime.InteropServices.COMException){return false;}
    }
}
