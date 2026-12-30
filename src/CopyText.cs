using System;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Automation;

namespace DrewOrbit;

internal static class CopyText
{
    internal static bool Previous(string cmd)=>Regex.IsMatch(cmd,@"^copy (?:what i (?:just )?said|the last thing i said|my (?:last|previous) (?:request|sentence|message|words))(?: (?:please|to (?:the |my )?clipboard))?$");
    // Treat the remainder as text, even if it contains an imperative sentence.
    internal static string? Literal(string speech)
    {
        var q=Actions.CommandText(speech);
        var m=Regex.Match(q,@"(?i)^(?:copy (?:what i(?:'m|’m| am) saying|what i say(?: next)?|the following(?: text)?|this text|these words|this sentence|exactly this|the words|this(?=[:]))|put (?:this|the following) (?:on|in) (?:my |the )?clipboard)(?:\s*[:,—-]\s*|\s+)(.+)$");
        if(!m.Success)return null;
        var text=m.Groups[1].Value;
        if(Regex.IsMatch(text,@"(?i)^(?:on|in|under|from) (?:the|this|my) (?:screen|window|page|cursor|pointer|mouse)\b"))return null;
        return text;
    }
    internal static string Commit(string text,string message)
    {
        if(string.IsNullOrWhiteSpace(text)||text.IndexOf('\0')>=0)return "I didn’t find any text to copy.";
        try{
            System.Windows.Clipboard.SetText(text);
            return System.Windows.Clipboard.GetText()==text?message:"I couldn’t verify the clipboard.";
        }catch(System.Runtime.InteropServices.ExternalException){return "The clipboard is busy. I couldn’t verify the copy.";}
    }
    internal static string? ScreenSource(string cmd)
    {
        cmd=Regex.Replace(cmd,@"(?:,? (?:please|for me|to (?:the |my )?clipboard))+$","");
        if(Regex.IsMatch(cmd,@"^copy (?:this|that|it|(?:(?:the|my) )?(?:selection|selected text|highlighted text|text i (?:selected|highlighted)|what i (?:selected|highlighted)))$"))return "copy selected text";
        if(Regex.IsMatch(cmd,@"^copy (?:(?:what(?:'s|’s| is| i see)|all|everything)(?: of)? )?(?:(?:the |this |that )?(?:text|words|writing) )?(?:visible |shown |displayed )?(?:on|in|from) (?:the |my |this |that )?(?:screen|window|page)$")||
           Regex.IsMatch(cmd,@"^copy (?:the |all the |all )?(?:visible|screen|on screen) text$"))return "copy visible text";
        if(Regex.IsMatch(cmd,@"^copy (?:the |this |that )?(?:text|words|title|label|line|paragraph|what s) (?:right here|here|there|under (?:the |my )?(?:mouse|pointer|cursor)|i(?: am|'m|’m) pointing (?:at|to))$"))return "point";
        return null;
    }
    internal static bool Unspecified(string cmd)=>Regex.IsMatch(cmd,@"^copy (?:this text|what i say(?: next)?|what i(?:'m|’m| am) saying|the following(?: text)?|what i (?:just )?said|this (?:sentence|picture|photo|image|video)|that (?:picture|photo|image|video))[:.,]?$");
}
public static partial class Desktop
{
    internal static string VisibleLabel(Pointing point,CancellationToken ct)
    {
        var h=point.Window;
        Check(h);
        var p=point.Cursor;
        AutomationElement? Find(){
            ct.ThrowIfCancellationRequested();point.CheckClick(h);
            var el=AutomationElement.FromPoint(new System.Windows.Point(p.X,p.Y));
            for(int depth=0;el!=null && depth<6;depth++,el=TreeWalker.RawViewWalker.GetParent(el)){
                var c=el.Current;
                if(c.IsPassword || c.IsOffscreen || !c.BoundingRectangle.Contains(p.X,p.Y) ||
                    c.ControlType==ControlType.Edit || c.ControlType==ControlType.Document || c.ControlType==ControlType.Window)return null;
                if(!string.IsNullOrWhiteSpace(c.Name) && c.ControlType!=ControlType.Pane && c.ControlType!=ControlType.Group)
                    return InWindow(h,el)?el:null;
            }
            return null;
        }
        var first=Find();if(first==null)return "";
        string text=first.Current.Name;
        var current=Find();
        return current!=null && Automation.Compare(first,current) && text==current.Current.Name?text:"";
    }
}
