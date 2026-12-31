using System;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Automation;
namespace DrewOrbit;
public static partial class Desktop
{
    // Apply only to action prefixes. Leave quoted text, names and dictated values alone.
    internal static string FluentAction(string raw)
    {
        if(raw.IndexOfAny(new[]{'"','“','”'})>=0)return raw;
        // Preserve signed numeric tokens before Words can erase their sign.
        if(Regex.IsMatch(raw,@"[+\-\u2013\u2014\u2212\uFF0B\uFF0D\uFE62\uFE63]\s*\p{Nd}"))return raw;
        var text=Words(AssistantAddress.Body(raw));
        if(Regex.IsMatch(text,@"\b(?:not|no|never|don t|won t|should|if|why|how|instead|except|twice|times|then|or|without|cancel|stop)\b"))return raw;
        if(Regex.IsMatch(raw,@"[/:\\@#=+]|[.]\w") || Regex.IsMatch(text,@"\b(?:type|write|paste|search|say|dictate|rename|message|send)\b"))return raw;
        var compact=Regex.Replace(text,@"^(?:(?:uh+|um+|oh+|well|okay|so|hey orbit|please|actually|just|(?:could|would|can|will) you|i (?:want|need) you to) )+","");
        var match=Regex.Match(compact,@"^(click|press|tap|hit|select|choose|pick|open|show|switch|bring|take|go|scroll) ");
        if(!match.Success)return raw;
        var verb=match.Groups[1].Value;
        var rest=Regex.Replace(compact.Substring(match.Length),@"^(?:(?:"+verb+@"|uh+|um+) )+","");
        if(rest.Length==0 || Regex.IsMatch(rest,@"\b(?:and|but|back|undo|type|write|say|search)\b"))return raw;
        return verb+" "+rest==text ? raw : verb+" "+rest;
    }
    internal static bool RecoveryRequest(string raw)
    {
        if(raw.IndexOfAny(new[]{'"','“','”'})>=0)return false;
        var text=Words(AssistantAddress.Body(raw));
        var core=Regex.Replace(text,@"^(?:(?:uh+|um+|oh+|well|okay|so|no|wait|actually|sorry|oops|please|just|orbit|can you|could you|would you|i meant|that s wrong|wrong one) )+","");
        core=Regex.Replace(core,@"(?: please| for me| real quick)+$","");
        core=Regex.Replace(core,@"\b(go|back|return|take|undo)(?: (?:uh |um )?\1\b)+","$1");
        core=Regex.Replace(core,@"^(go back)(?: go back)+$","$1");
        // A restarted request is still one reversal: "back, go back" or "go ba, go back".
        core=Regex.Replace(core,@"^(?:(?:go|back|ba|b|uh+|um+) )+(?=go back\b)","");
        core=Regex.Replace(core,@"^go (?:(?:uh+|um+) )+back$","go back");
        if(Regex.IsMatch(core,@"^(?:undo (?:that|it|the last action)|undo|put it back|reverse that|take that back|restore the previous page)$"))return true;
        return core!=text && Regex.IsMatch(core,@"^(?:go back|take me back|return to (?:the )?previous page|back|go back to (?:the )?(?:previous page|results))$");
    }
    internal sealed record PageStep(nint Window,uint Pid,string Tab,string Before,string After,long Time)
    {
        internal string? LinkSet {get;init;}
        internal bool ResultsOnly {get;init;}
        internal bool Matches(nint window,uint pid,string tab,string url,long now)=>
            Window==window && Pid==pid && Tab.Length>0 && Tab==tab && After==url && Before!=After && now-Time is >=0 and <=45000;
    }
    internal readonly record struct TabBox(double Left,double Top,double Right,double Bottom);
    static TabBox BoxOf(AutomationElement e)=>BoxOf(e.Current.BoundingRectangle);
    static TabBox BoxOf(System.Windows.Rect r)=>new(r.Left,r.Top,r.Right,r.Bottom);
    // Browser tabs sit above the page, or beside it in a vertical tab layout. Tabs inside the page overlap it.
    internal static T[] StripTabs<T>(System.Collections.Generic.IEnumerable<T> tabs,Func<T,TabBox> bounds,TabBox page)
    {
        var all=tabs.Select(t=>(Tab:t,Box:bounds(t))).Where(t=>t.Box.Right>t.Box.Left).ToArray();
        var above=all.Where(t=>t.Box.Bottom<=page.Top).ToArray();
        var beside=all.Where(t=>t.Box.Right<=page.Left || t.Box.Left>=page.Right).ToArray();
        // A vertical list can start higher than the page does. Its first tabs still line up with the rest.
        var lower=beside.Where(t=>t.Box.Bottom>page.Top).ToArray();
        bool column=lower.Length>0 && above.All(t=>beside.Contains(t) && lower.Any(l=>Math.Abs(l.Box.Left-t.Box.Left)<=2 && Math.Abs(l.Box.Right-t.Box.Right)<=2));
        return (column?beside:above).Select(t=>t.Tab).ToArray();
    }
    static string CurrentTabKey(nint h,AutomationElement page)
    {
        try{
            AutomationElement[] tabs;
            using((tabProperties??=CreateTabProperties()).Activate())tabs=Controls(AutomationElement.FromHandle(h),ControlType.TabItem); // Read just now, in one request.
            var tab=StripTabs(tabs.Where(t=>!t.Cached.IsOffscreen),t=>BoxOf(t.Cached.BoundingRectangle),BoxOf(page))
                .SingleOrDefault(t=>t.GetCachedPropertyValue(SelectionItemPattern.IsSelectedProperty) is true);
            return tab==null?"":string.Join(".",tab.GetRuntimeId());
        }catch(Exception e) when(e is ElementNotAvailableException or InvalidOperationException or System.Runtime.InteropServices.COMException){return "";}
    }
}
