using System;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Automation;
namespace DrewOrbit;
public static partial class Desktop{
    internal static (string text,bool photos)? WebGoal(string cmd,string title){
        string q=Words(Actions.CommandText(cmd));
        var m=Regex.Match(q,@"^(?:now |then |and )*(?:(?:search (?:on )?google(?: for)?|google|look up) (.{2,90}?)(?: on google)?|(show me|find me|pull up|show|find) (?:a |an |some |another |useful |good )*(?:pictures?|images?|photos?) (?:of |for )(.{2,90}))$");
        if(!m.Success||Regex.IsMatch(q,@"\b(?:do not|never|password|private|account|address|security|and then|new tab|credit|card|token|secret|my|email|passcode|pin|instead|code)\b|\d{5}"))return null;
        bool photos=m.Groups[3].Success;
        string term=photos?m.Groups[3].Value:m.Groups[1].Value;
        // Words drops symbols, so take the search text from the request itself.
        var raw=Regex.Match(Actions.CommandText(cmd).TrimEnd(' ','.','?','!'),@"(?i)\b(?:(?:search (?:on )?google(?: for)?|google|look up)|(?:pictures?|images?|photos?) (?:of|for))[\s,:]+(.{1,120}?)(?:\s+on google)?$");
        if(raw.Success && Words(raw.Groups[1].Value)==term)term=raw.Groups[1].Value;
        if(term is "him" or "her" or "them" or "it" or "this" or "that"){
            var current=Regex.Match(title,@"^([\p{L}][\p{L} .'-]{1,75}) - (?:Google Search|Wikipedia)\b");
            if(!current.Success)return null;
            term=current.Groups[1].Value;
        }
        if(!photos && !q.Contains("google"))return null;
        return(Actions.WithoutPlease(term),photos);
    }
    /// <summary>Nothing was typed yet. The search can open the way every website opens, without the address bar.</summary>
    internal sealed class NoAddressField():InvalidOperationException("I couldn't confirm the browser address field.");
    internal static string GoogleInTab(IntPtr h,string text,bool photos,CancellationToken ct,Action<string> log){
        ct.ThrowIfCancellationRequested();var page=FirstPage(h,ct,WebPage);var original=Val(page);
        var url="https://www.google.com/search?"+(photos?"udm=2&":"")+"q="+Uri.EscapeDataString(text);
        BrowserFocus(h,ct,log);ct.ThrowIfCancellationRequested();
        Send(Key(17),Key(76),Key(76,2),Key(17,2));
        ShortPause.Wait(()=>AutomationElement.FocusedElement is {} at && AddressField(h,page,at),400,ct); // It goes on as soon as the field is there.
        ct.ThrowIfCancellationRequested();RequireFocus(h);
        var field=AutomationElement.FocusedElement;
        Check(h);
        if(Val(page)!=original)throw Error("The page changed, so I didn't search.");
        if(field==null || !AddressField(h,page,field))throw new NoAddressField();
        log("verified address field");var activity=Measure();
        var keys=url.SelectMany(c=>new[]{Key(0,4,c),Key(0,6,c)}).ToArray();
        ct.ThrowIfCancellationRequested();activity.RequireUnchanged();Send(keys);
        // The browser may still add its own suggestion to the address, so this pause stays.
        ct.WaitHandle.WaitOne(190);ct.ThrowIfCancellationRequested();RequireFocus(h);
        if(!AddressField(h,page,field)||Val(field)!=url || Val(page)!=original)throw Error("The typed address didn't match. I didn't submit it.");
        log("verified text");Send(Key(13),Key(13,2));
        for(int i=0;i<60;i++){
            ct.WaitHandle.WaitOne(175);ct.ThrowIfCancellationRequested();RequireFocus(h);
            try{
                var next=WebPage(h);var u=new Uri(Val(next));
                if(u.Host!="www.google.com"||u.AbsolutePath!="/search"||!Words(next.Current.Name).Contains(Words(text)))continue;
                if(photos){
                    if(!u.Query.Contains("udm=2"))continue;
                    var images=Controls(next,ControlType.Image).Where(x=>!x.Current.IsOffscreen && x.Current.BoundingRectangle.Width>95 && x.Current.BoundingRectangle.Height>85).ToArray();
                    if(images.Length==0)continue;
                    log("visible photo candidates "+images.Length);
                }
                var frame=CaptureMoment(h);log("verified results age="+(Environment.TickCount64-frame.At));
                return "Showing Google "+(photos?"Images ":"results ")+"for "+text+".";
            }catch(InvalidOperationException){}catch(ElementNotAvailableException){}
        }
        throw Error("I couldn't verify the Google results in this tab.");
    }
}
