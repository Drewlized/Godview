using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Automation;
namespace DrewOrbit;
public static partial class Desktop{
    internal static string? TabGoal(string cmd){
        var m=Regex.Match(cmd,@"^(?:(?:hey |drew )?orbit |please |can you |could you |would you |so |now |just )*(?:select |choose |click (?:on )?|activate |open |bring (?:up )?|show |go (?:back )?to |switch (?:over |back )?to |focus |return to |pull up |take me (?:back )?to )(?:my |the )?(?:(?:(?:browser|folder|explorer|file explorer|notepad) )?tab (?:for |with |called |named |titled )?(.+?)|(.+?) (?:(?:browser|folder|explorer|file explorer|notepad) )?tab)(?: to the front| please)?$");
        if(!m.Success)return null;
        string title=m.Groups[1].Value+m.Groups[2].Value;
        return title.Length>=3 && !Regex.IsMatch(title,@"\b(?:and|then|other|previous|next|last|first|new|current|this|that|close|delete|instead|not)\b")?title:null;
    }
    internal static string TabName(string text)=>TabState().Replace(text,"").Trim();
    // Chrome and Edge add these to a tab's accessible name. They change while the
    // tab stays the same. Only a complete ending counts, never words in a title.
    [GeneratedRegex(@"(?i)(?: - (?:audio playing|playing audio|audio muted|muted|inactive tab|crashed|network error|(?:camera and microphone |microphone |camera )recording|(?:tab|desktop) content shared|(?:bluetooth|usb|hid) device connected|bluetooth scan active|serial port connected|video playing in picture-in-picture mode|(?:high )?memory usage(?: - .*)?|[\d.,]+ ?[KMG]B freed up))+$")]
    private static partial Regex TabState();
    // "Go to the audio tab" in the settings of the program in front. Many programs show these tabs as
    // a list at the side. Null when nothing there has exactly that name, so open documents come next.
    internal static string? TabInProgram(IntPtr h,string title,string request,CancellationToken ct,Action before){
        if(h==0 || GetForegroundWindow()!=h || Regex.IsMatch(request,@"\b(?:browser|folder|explorer|notepad) tab\b"))return null;
        try{
            // A program that can't be operated has no tabs for this. The title can still be an open page.
            try{if(Browser(h) || ProcessName(Check(h)) is "explorer" or "notepad")return null;}
            catch(InvalidOperationException){return null;}
            string wanted=Words(title);
            var root=AutomationElement.FromHandle(h);
            foreach(var kind in new[]{ControlType.TabItem,ControlType.ListItem,ControlType.TreeItem}){
                var hits=Controls(root,kind).Where(t=>!t.Current.IsOffscreen && t.Current.IsEnabled && Words(t.Current.Name)==wanted &&
                    t.TryGetCurrentPattern(SelectionItemPattern.Pattern,out _)).Take(2).ToArray();
                if(hits.Length>1)return "I see more than one “"+ShortTitle(hits[0].Current.Name)+"” here. Say “show numbers” to choose.";
                if(hits.Length==0)continue;
                var selection=(SelectionItemPattern)hits[0].GetCurrentPattern(SelectionItemPattern.Pattern);
                string name=ShortTitle(hits[0].Current.Name);
                if(selection.Current.IsSelected)return name+" is already open.";
                ct.ThrowIfCancellationRequested();before();RequireFocus(h);
                // Qt programs mark the row as selected and keep showing the old page. The arrow keys turn the page.
                if(hits[0].Current.FrameworkId!="Qt" || !StepTo(h,hits[0],ct,before))selection.Select();
                return SpinWait.SpinUntil(()=>ct.IsCancellationRequested || selection.Current.IsSelected,1200) && !ct.IsCancellationRequested?"Showing "+name+".":"I couldn’t verify the tab.";
            }
        }catch(ElementNotAvailableException){}catch(System.ComponentModel.Win32Exception){}
        return null;
    }
    static bool StepTo(IntPtr h,AutomationElement row,CancellationToken ct,Action before){
        var walker=TreeWalker.ControlViewWalker;
        var list=walker.GetParent(row);if(list==null)return false;
        var rows=Controls(list,row.Current.ControlType).Take(60).ToArray();
        int At(){var f=AutomationElement.FocusedElement;return f==null?-1:Array.FindIndex(rows,r=>Automation.Compare(r,f));}
        int to=Array.FindIndex(rows,r=>Automation.Compare(r,row)),from=At();
        if(to<0)return false;
        if(from<0){
            // From another part of the window the row itself takes the cursor first.
            try{row.SetFocus();}catch(InvalidOperationException){return false;}
            if(ct.WaitHandle.WaitOne(80))ct.ThrowIfCancellationRequested();
            if((from=At())<0)return false;
        }
        if(from==to)return false;
        ct.ThrowIfCancellationRequested();before();RequireFocus(h);
        ushort key=(ushort)(to>from?40:38);
        Send(Enumerable.Range(0,Math.Abs(to-from)).SelectMany(_=>new[]{Key(key),Key(key,2)}).ToArray());
        return SpinWait.SpinUntil(()=>ct.IsCancellationRequested || At()==to,800) && !ct.IsCancellationRequested;
    }
    internal static string FocusNamedTab(string goal,CancellationToken ct,string request="",Action? before=null){
        var found=new List<(IntPtr h,AutomationElement tab,string name,int score)>();
        var idle=Measure();
        foreach(var h in Windows().Take(32)){
            ct.ThrowIfCancellationRequested();
            try{
                var process=ProcessName(Check(h));
                if(Regex.IsMatch(request,@"\b(?:folder|explorer) tab\b") && process!="explorer" ||
                   request.Contains("notepad tab") && process!="notepad" ||
                   request.Contains("browser tab") && process is "notepad" or "explorer")continue;
                if(process is not ("explorer" or "notepad" or "chrome" or "msedge" or "brave" or "firefox" or "vivaldi" or "opera"))continue;
                var root=AutomationElement.FromHandle(h);
                var doc=Controls(root,ControlType.Document).FirstOrDefault(x=>!x.Current.IsOffscreen)?.Current.BoundingRectangle;
                bool native=process is "explorer" or "notepad";
                if(!native && doc==null)continue;
                var all=Controls(root,ControlType.TabItem).Where(t=>!t.Current.BoundingRectangle.IsEmpty);
                double nativeLimit=root.Current.BoundingRectangle.Top+170;
                foreach(var t in native?all.Where(t=>t.Current.BoundingRectangle.Bottom<=nativeLimit).ToArray():StripTabs(all,BoxOf,BoxOf(doc!.Value))){
                    var name=TabName(t.Current.Name);
                    var key=" "+Words(name)+" ";var title=Words(goal);
                    int score=Words(name)==title?3:key.StartsWith(" "+title+" ")?2:key.Contains(" "+title+" ")?1:0;
                    if(score>0)found.Add((h,t,name,score));
                }
            }catch(ElementNotAvailableException){}catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}
        }
        var best=found.OrderByDescending(x=>x.score).Take(2).ToArray();
        if(best.Length==0)return "I couldn’t find that title in the visible browser, Explorer or Notepad tabs.";
        // Showing a tab changes nothing, so equal titles need no question. The window in front comes first in the list.
        var a=best[0];ct.ThrowIfCancellationRequested();idle.RequireUnchanged();
        before?.Invoke();
        bool browser=Browser(a.h);
        if(browser && idle.Window==a.h)BrowserFocus(a.h,ct);else Focus(a.h);
        ct.ThrowIfCancellationRequested();idle.RequireInput(Measure(),false);
        if(TabName(a.tab.Current.Name)!=a.name || !a.tab.TryGetCurrentPattern(SelectionItemPattern.Pattern,out var selection))return "The tab changed.";
        if(browser)return ActivateTab(a.h,a.tab,(SelectionItemPattern)selection,ct,before,"Showing "+ShortTitle(a.name)+".");
        return SelectNativeTab(a.h,a.tab,(SelectionItemPattern)selection,a.name,idle,ct,before);
    }
    // Explorer and Notepad. A tab behind another app is refused here too, as in a browser.
    static string SelectNativeTab(IntPtr h,AutomationElement tab,SelectionItemPattern pick,string name,Activity idle,CancellationToken ct,Action? before){
        string shown="Showing "+ShortTitle(name)+".";
        RequireFocus(h);
        if(pick.Current.IsSelected)return shown; // Bringing the window forward was enough.
        System.Drawing.Point? spot=null;
        System.Windows.Rect box=default;
        bool Clear(){
            box=tab.Current.BoundingRectangle;
            if(!tab.Current.IsEnabled || tab.Current.IsOffscreen || box.IsEmpty)return false;
            var p=ActionPoint(tab);spot=p;
            return TopAt(p)==h && Receives(tab,p) && tab.Current.BoundingRectangle==box;
        }
        // A window that was just restored can still be sliding into place.
        if(!Settled(Clear,ct))return spot is {} hidden?Covering(h,hidden,"That tab",tab):"That tab isn’t in view, so I stopped.";
        if(TabName(tab.Current.Name)!=name || tab.Current.BoundingRectangle!=box)return "The tab changed.";
        // Nothing slow comes after this.
        before?.Invoke();
        idle.RequireInput(Measure(),false);RequireFocus(h);
        if(TopAt(spot!.Value)!=h)return Covering(h,spot.Value,"That tab");
        ct.ThrowIfCancellationRequested();
        pick.Select();
        return SpinWait.SpinUntil(()=>ct.IsCancellationRequested || pick.Current.IsSelected,1200) && !ct.IsCancellationRequested?shown:"I couldn’t verify the tab.";
    }
}

