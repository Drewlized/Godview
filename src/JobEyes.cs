using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Automation;

namespace DrewOrbit;

// What the watcher may read from Windows while a job is shown. It reads names and roles.
// The text of a field is read only after its name was found to be harmless.
public static partial class Desktop{
    // Start, search and the taskbar only lead to an app. The app that follows is what counts.
    static bool JobShell(string process)=>process is "searchhost" or "searchapp" or "startmenuexperiencehost" or "shellexperiencehost" or "textinputhost" or "lockapp";
    static bool JobBrowser(string process)=>process is "chrome" or "msedge" or "brave" or "firefox" or "vivaldi" or "opera";
    // Several store apps share one process, so their window title tells them apart.
    internal static (string App,string Name)? JobAppOf(IntPtr h){
        if(!Candidate(h))return null;
        GetWindowThreadProcessId(h,out uint pid);
        try{
            string process=ProcessName(pid);
            if(JobShell(process))return null;
            if(process=="applicationframehost"){
                string title=Regex.Split(Name(h),@" [-–—] ")[^1].Trim();
                return title.Length is 0 or >40?null:("store:"+title.ToLowerInvariant(),title);
            }
            return (process,process=="explorer"?"File Explorer":Program(pid));
        }catch(Exception e) when(e is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception){return null;}
    }
    // Terminals, password managers, system prompts and administrator apps are refused here
    // for the same reasons as everywhere else.
    internal static bool JobAllowed(IntPtr h){try{Check(h);return true;}catch(Exception e) when(e is InvalidOperationException or ArgumentException or System.ComponentModel.Win32Exception){return false;}}
    // Null is not a browser. No clear answer counts as private.
    internal static bool? JobPrivateWindow(IntPtr h,CancellationToken token){
        GetWindowThreadProcessId(h,out uint pid);
        var kind=new StringBuilder(200);GetClassName(h,kind,kind.Capacity);
        string process;
        try{process=ProcessName(pid);}catch(Exception e) when(e is ArgumentException or InvalidOperationException){return true;}
        if(!PrivateWindow.Applies(process,kind.ToString()))return null;
        return PrivateCheck(h,process,kind.ToString(),Name(h),token).GetAwaiter().GetResult()!=PrivateWindow.Answer.Normal;
    }
    // The whole address, only to decide what may be kept of it. "" when there is none.
    internal static string JobAddress(IntPtr h){
        try{return Browser(h)?Val(WebPage(h)):"";}
        catch(Exception e) when(e is InvalidOperationException or ElementNotAvailableException or COMException or ArgumentException or TimeoutException){return "";}
    }

    // The app window that a press at p belongs to. An open menu belongs to the window under it.
    internal static (IntPtr Window,bool Own,bool Desk) JobWindowAt(Point p){
        var top=GetAncestor(WindowFromPoint(p),2);
        GetWindowThreadProcessId(top,out uint pid);
        if(pid==(uint)Environment.ProcessId)return (0,true,false);
        var front=GetForegroundWindow();
        if(top!=front && front!=IntPtr.Zero && PopupOf(front,top))top=front;
        return (Candidate(top)?top:0,false,IconHost(top));
    }

    static readonly HashSet<string> jobRoles=["Button","Hyperlink","CheckBox","RadioButton","TabItem","MenuItem","ListItem","TreeItem","DataItem","ComboBox","SplitButton","Edit","Document","Slider","Spinner","TitleBar","ScrollBar","Thumb"];
    static string JobRole(AutomationElement e)=>e.Current.ControlType.ProgrammaticName.Replace("ControlType.","");
    // Null: nothing here has a role that could be repeated.
    static AutomationElement? JobControl(AutomationElement? node){
        for(int i=0;i<12 && node!=null;i++,node=TreeWalker.RawViewWalker.GetParent(node)){
            string role=JobRole(node);
            // In a list with columns, the name in a row is a field of its own. The row is what was pressed,
            // unless that name is being changed.
            if(role=="Edit" && !node.Current.HasKeyboardFocus && TreeWalker.RawViewWalker.GetParent(node) is {} row && JobRole(row) is "ListItem" or "DataItem")continue;
            if(jobRoles.Contains(role) || role is "Custom" or "Image" && node.TryGetCurrentPattern(InvokePattern.Pattern,out _))return node;
            if(role=="Window")return null;
        }
        return null;
    }
    // The nearest named group, and whether the control is part of a web page.
    static (string Near,bool Page) JobAround(IntPtr h,AutomationElement node,string own){
        string near="";
        bool page=false,row=JobRole(node) is "ListItem" or "DataItem" or "TreeItem";
        var up=TreeWalker.ControlViewWalker.GetParent(node);
        for(int i=0;i<40 && up!=null;i++,up=TreeWalker.ControlViewWalker.GetParent(up)){
            var c=up.Current;
            string role=JobRole(up);
            if(role=="Document"){page=true;break;}
            if(c.NativeWindowHandle==h.ToInt64())break;
            // "Open" in the row of one order is another button than "Open" in the next. What the row says is not kept.
            if(near=="" && !row && role is "ListItem" or "DataItem" && Clean(c.Name??"",300) is {Length:>0} line && line!=own)near=JobRules.Hidden(line);
            if(near=="" && role is "Group" or "Pane" or "List" or "Table" or "DataGrid" or "Tree" or "ToolBar" or "Menu" or "Tab" or "Window"){
                string name=Clean(c.Name??"",300);
                if(name.Length is >0 and <=60 && name!=own)near=name;
            }
        }
        return (near,page);
    }
    // Which window of the app this is: its own one, or a small one that belongs to it.
    internal static string JobBox(IntPtr h)=>Browser(h)?"":JobDialog(h)?JobRules.Box(Name(h)):JobRules.Main;
    // Whether what a button opens is open. A split button does something else than open its list.
    static bool? JobOpened(AutomationElement e)=>JobRole(e) is "Button" or "MenuItem" or "Hyperlink" && e.TryGetCurrentPattern(ExpandCollapsePattern.Pattern,out var p)?
        ((ExpandCollapsePattern)p).Current.ExpandCollapseState switch{ExpandCollapseState.Expanded=>true,ExpandCollapseState.Collapsed=>false,_=>null}:null;
    static bool? JobOn(AutomationElement e)=>e.TryGetCurrentPattern(TogglePattern.Pattern,out var p)?((TogglePattern)p).Current.ToggleState switch{ToggleState.On=>true,ToggleState.Off=>false,_=>null}:null;
    static SeenPress? JobSee(IntPtr h,AutomationElement? hit,(string App,string Name) app){
        var node=JobControl(hit);
        if(node==null)return null;
        var c=node.Current;
        string role=JobRole(node),name=c.IsPassword?"":Clean(c.Name??"",300);
        bool browser=Browser(h);
        var (near,page)=JobAround(h,node,name);
        return new(app.App,app.Name,role,name,c.AutomationId??"",near,null,browser,browser && page,"",c.IsPassword,JobBox(h));
    }
    internal static (SeenPress? Seen,Func<bool?>? On) JobPress(IntPtr h,Point p,(string,string) app){
        var node=AutomationElement.FromPoint(new System.Windows.Point(p.X,p.Y));
        var seen=JobSee(h,node,app);
        if(seen is {Role:"Hyperlink"} && JobOpened(JobControl(node)!)==false)return (seen with{Opens=true},null);
        if(seen is not {Role:"CheckBox" or "Button" or "MenuItem"})return (seen,null);
        var box=JobControl(node)!;
        // Read before the press takes effect.
        // A menu, or a list that opens while the mouse button is still down, can look open already.
        if(seen.Role!="MenuItem" && JobOpened(box)==false)seen=seen with{Opens=true};
        // A menu closes when it is pressed, so its tick is read before.
        if(seen.Role=="MenuItem"){bool? now=JobOn(box);return (seen,now==null?null:()=>!now);}
        // A switch in Settings is a button that can be on or off. One whose name changes with it, such as "Mute", stays a press.
        if(JobOn(box)==null)return (seen,null);
        return (seen,()=>{try{return Clean(box.Current.Name??"",300)==seen.Name?JobOn(box):null;}catch(Exception e) when(JobGone(e)){return null;}});
    }
    internal static bool JobGone(Exception e)=>e is ElementNotAvailableException or InvalidOperationException or COMException or ArgumentException or TimeoutException or System.ComponentModel.Win32Exception;
    // The label of an icon on the desktop, so the person can be told which file to open.
    internal static string JobIcon(Point p){
        try{var hit=AutomationElement.FromPoint(new System.Windows.Point(p.X,p.Y));return JobRole(hit)=="ListItem"?Clean(hit.Current.Name??"",80):"";}
        catch(Exception e) when(JobGone(e)){return "";}
    }

    // The field that has the keyboard. The recorder needs to know that the text changed. Only an
    // ordinary field gives the text itself. A document gives a number made from it.
    internal static (SeenField? Field,SeenPress? Focus) JobFocus(IntPtr h,(string App,string Name) app){
        var e=AutomationElement.FocusedElement;
        if(e==null || !InWindow(h,e))return (null,null);
        var seen=JobSee(h,e,app);
        if(seen==null)return (null,null);
        var node=JobControl(e)!;
        if(seen.Role is not ("Edit" or "Document" or "ComboBox"))return (null,seen);
        if(seen.Role=="Document" && seen.Browser)return (null,seen); // The page itself.
        string key=string.Join(".",node.GetRuntimeId());
        bool secret=seen.Secret || JobRules.Private(seen.Name) || JobRules.Private(seen.Id) || JobRules.PrivateName(seen.Name) || JobRules.Private(node.Current.HelpText);
        string? text=null;
        if(!secret){
            text=JobText(node,20000);
            if(text!=null && (seen.Role=="Document" || seen.Browser && !seen.Page))text=text.Length+"/"+text.GetHashCode();
            if(seen.Role=="ComboBox" && text==null)return (null,seen);
        }
        return (new(key,app.App,app.Name,seen.Role,seen.Name,seen.Id,seen.Near,text,secret,seen.Browser,seen.Page,Box:seen.Box),seen with{Secret=secret});
    }
    static string? JobText(AutomationElement e,int most){
        if(e.TryGetCurrentPattern(ValuePattern.Pattern,out var v)){
            string text=((ValuePattern)v).Current.Value??"";
            return text.Length>most?text[..most]:text;
        }
        return e.TryGetCurrentPattern(TextPattern.Pattern,out var t)?((TextPattern)t).DocumentRange.GetText(most).TrimEnd('\r','\n'):null;
    }
}
