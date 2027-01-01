using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Automation;

namespace DrewOrbit;

public static partial class Desktop{
    sealed record FocusTab(AutomationElement Element,SelectionItemPattern Selection,string Title,string Id,bool Selected);
    static bool FocusTabUnavailable(Exception e)=>e is ElementNotAvailableException or ElementNotEnabledException
        or InvalidOperationException or COMException or System.ComponentModel.Win32Exception or UnauthorizedAccessException
        or ArgumentException or NotSupportedException;
    // Notification counts can change without navigation. Preserve the whole
    // title, including separators in song names and site names.
    internal static string FocusTabTitle(string name){
        string title=TabName(name);
        return Regex.Replace(title,@"^\([0-9]{1,5}\+?\)\s*|\s*\([0-9]{1,5}\+?\)$","").Trim();
    }
    static bool SameFocusTitle(string a,string b)=>StringComparer.OrdinalIgnoreCase.Equals(FocusTabTitle(a),FocusTabTitle(b));

    // Do not inspect field values, URLs or page text. Only read names after
    // establishing that the element belongs to the window's tab strip.
    static FocusTab[] ReadFocusTabs(nint window,CancellationToken token){
        token.ThrowIfCancellationRequested();
        if(window==0 || !Viewable(window))return [];
        bool browser=Browser(window);
        var root=AutomationElement.FromHandle(window);
        if(!browser && root.Current.FrameworkId!="WPF")return [];
        bool InStrip(AutomationElement tab){
            bool container=false;
            var walk=TreeWalker.ControlViewWalker;
            var node=tab;
            for(int depth=0;depth<32;depth++){
                token.ThrowIfCancellationRequested();
                node=walk.GetParent(node);
                if(node==null)return false;
                if(Automation.Compare(node,root))return browser || container;
                var role=node.Current.ControlType;
                if(role==ControlType.Document || role==ControlType.TabItem || role==ControlType.Window)return false;
                if(role==ControlType.Tab)container=true;
            }
            return false;
        }
        // Reject page descendants before measuring the strip. An ARIA tab
        // positioned above the page must not hide the real vertical tab list.
        var page=browser?Controls(root,ControlType.Document).Where(d=>!d.Current.IsOffscreen)
            .Select(BoxOf).Where(r=>r.Right>r.Left && r.Bottom>r.Top)
            .OrderByDescending(r=>(r.Right-r.Left)*(r.Bottom-r.Top)).FirstOrDefault():default;
        if(browser && page==default)return [];
        var tabs=Controls(root,ControlType.TabItem).Where(t=>{
            token.ThrowIfCancellationRequested();
            if(t.Current.IsOffscreen)return false;
            var r=BoxOf(t);
            if(!(r.Right>r.Left && r.Bottom>r.Top))return false;
            if(browser && r.Bottom>page.Top && r.Right>page.Left && r.Left<page.Right)return false;
            return InStrip(t);
        }).ToArray();
        if(browser)tabs=StripTabs(tabs,BoxOf,page);
        var found=new List<FocusTab>();
        foreach(var tab in tabs){
            token.ThrowIfCancellationRequested();
            if(tab.Current.IsPassword || !tab.Current.IsEnabled ||
               !tab.TryGetCurrentPattern(SelectionItemPattern.Pattern,out var pattern))continue;
            string name=tab.Current.Name;
            if(string.IsNullOrWhiteSpace(name) || name.Length>512 || name.Any(char.IsControl) || CredentialText.Contains(name))continue;
            var selection=(SelectionItemPattern)pattern;
            string id=string.Join(".",tab.GetRuntimeId());
            string title=browser?FocusTabTitle(name):name.Trim();
            if(id.Length>0 && title.Length>0)found.Add(new(tab,selection,title,id,selection.Current.IsSelected));
        }
        token.ThrowIfCancellationRequested();
        return found.ToArray();
    }
    internal static string[] FocusTabNames(nint window,CancellationToken token){
        try{return ReadFocusTabs(window,token).Select(t=>t.Title).ToArray();}
        catch(Exception ex) when(FocusTabUnavailable(ex)){return [];}
    }
    internal static string? SelectedFocusTab(nint window,CancellationToken token){
        try{
            var tabs=ReadFocusTabs(window,token);
            var current=tabs.SingleOrDefault(t=>t.Selected);
            return current!=null && tabs.Count(t=>SameFocusTitle(t.Title,current.Title))==1?current.Title:null;
        }catch(Exception ex) when(FocusTabUnavailable(ex)){return null;}
    }
    internal static bool ActivateFocusTab(nint window,string exactName,CancellationToken token){
        token.ThrowIfCancellationRequested();
        if(window==0 || string.IsNullOrWhiteSpace(exactName))return false;
        try{
            var pid=Check(window);
            RequireFocus(window);
            FocusTab? Resolve()=>ReadFocusTabs(window,token).SingleOrDefault(t=>SameFocusTitle(t.Title,exactName));
            var tab=Resolve();
            if(tab==null)return false;
            void Recheck(){
                token.ThrowIfCancellationRequested();
                if(pid!=Check(window) || Resolve()?.Id!=tab.Id)throw new InvalidOperationException("The tab changed.");
                RequireFocus(window);
                token.ThrowIfCancellationRequested();
            }
            if(!tab.Selected){
                if(Browser(window)){
                    const string success="Selected";
                    if(ActivateTab(window,tab.Element,tab.Selection,token,null,success,verifyOrder:Recheck)!=success)return false;
                }else{
                    Recheck();
                    tab.Selection.Select();
                    if(!SpinWait.SpinUntil(()=>token.IsCancellationRequested || tab.Selection.Current.IsSelected,1200))return false;
                }
            }
            token.ThrowIfCancellationRequested();
            var after=ReadFocusTabs(window,token);
            RequireFocus(window);
            return pid==Check(window) && after.SingleOrDefault(t=>t.Selected)?.Id==tab.Id &&
                after.SingleOrDefault(t=>SameFocusTitle(t.Title,exactName))?.Id==tab.Id;
        }catch(Exception ex) when(FocusTabUnavailable(ex)){return false;}
    }
}
