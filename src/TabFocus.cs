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
        if(best.Length>1 && best[0].score==best[1].score)return "I found more than one. Which title do you mean, "+ShortTitle(best[0].name)+" or "+ShortTitle(best[1].name)+"?";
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
        if(!Settled(Clear,ct))return spot is {} hidden?Covering(h,hidden,"That tab"):"That tab isn’t in view, so I stopped.";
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

