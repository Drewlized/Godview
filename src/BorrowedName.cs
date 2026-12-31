using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Windows.Automation;
namespace DrewOrbit;
// Many icons have no name for Windows, but the app still tells what they are: in the little help text, in the
// name of the picture inside, in a label tied to them, or in the id that its programmer gave them. "Click refresh"
// finds such an icon through that. No picture is read and the mouse stays where it is.
internal static class BorrowedName{
    internal enum From{Own,Help,Inside,Label,Id}

    static readonly Regex marker=new(@"^(?:btn|cmd|button|icon|ico|img|tsb|tsmi|tb|tool ?button|tool ?strip ?button|app ?bar ?button)(?= )|(?<= )(?:btn|cmd|button|icon|ico|image|img|command|glyph)$",RegexOptions.CultureInvariant);
    // Words that name a part of the program and not what it does.
    static readonly Regex empty=new(@"^(?:button|btn|icon|image|picture|img|item|tool|toolbar|strip|part|main|root|content|container|control|panel|grid|view|box|template|custom|default|my|the|left|right|top|bottom|first|last|small|big|large|ok|x|glyph|symbol|wrapper|inner|outer|host|toggle|drop down|menu item)(?: (?:button|btn|icon|image|item|part|control|container|host|wrapper))*$",RegexOptions.CultureInvariant);

    /// <summary>"btnRefresh" and "SaveAsButton" become "Refresh" and "Save As". Ids that say no button, hold a number or name only a part of the program give nothing.</summary>
    internal static string OfId(string id){
        if(id.Length is <4 or >48 || Regex.IsMatch(id,@"[^A-Za-z_\-]"))return "";
        string words=Regex.Replace(Regex.Replace(id,@"[_\-]+"," "),@"(?<=[a-z])(?=[A-Z])|(?<=[A-Z])(?=[A-Z][a-z])"," ").Trim();
        string low=words.ToLowerInvariant();
        if(!marker.IsMatch(low))return "";
        for(int i=0;i<3;i++){
            var m=marker.Match(low);if(!m.Success)break;
            low=low.Remove(m.Index,m.Length).Trim();words=words.Remove(m.Index,m.Length).Trim();
        }
        var parts=low.Split(' ',StringSplitOptions.RemoveEmptyEntries);
        if(parts.Length is 0 or >4 || parts.Any(p=>p.Length<2) || !parts.Any(p=>p.Length>2) || !low.Any(c=>"aeiouy".Contains(c)) || empty.IsMatch(low))return "";
        return string.Join(" ",words.Split(' ',StringSplitOptions.RemoveEmptyEntries).Select(p=>char.ToUpperInvariant(p[0])+p[1..]));
    }
    /// <summary>The help text as a name: "Refresh (F5)" is "Refresh", and a whole sentence is an explanation, not a name.</summary>
    internal static string OfHelp(string help){
        string text=Regex.Replace(help.Split('\n','\r')[0].Trim(),@"\s*\((?:(?:Ctrl|Alt|Shift|Win|Cmd)\s*\+\s*)*[^()\s]{1,12}\)\s*$|\s+(?:Ctrl|Alt|Shift|Win)\s*\+\s*\S+$","",RegexOptions.IgnoreCase);
        text=text.TrimEnd('.','…',':',' ');
        return text.Length is >1 and <=40 && text.Split(' ').Length<=5 && text.Any(char.IsLetter) && !Regex.IsMatch(text,@"[.!?;]|https?:")?text:"";
    }

    /// <summary>The one name inside a button. Every word and picture there counts, also a price or a sentence that is no name: "Orange" beside "$3.50" gives nothing.</summary>
    internal static string OfInside(string[] names){
        var all=names.Select(n=>n.Trim()).Where(n=>n.Length>0).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        return all.Length==1?OfHelp(all[0]):"";
    }

    internal static void Cache(CacheRequest cache){
        cache.Add(AutomationElement.HelpTextProperty);cache.Add(AutomationElement.AutomationIdProperty);
    }
    /// <summary>The name for a control that has none of its own. Fresh asks the app again, right before a press.</summary>
    internal static (string Name,From Source) Of(AutomationElement control,bool fresh=false){
        try{
            var c=fresh?control.Current:control.Cached;
            string help=OfHelp(c.HelpText??"");
            if(help.Length>0)return (help,From.Help);
            // One picture or word inside. Two would be a guess.
            var inside=new List<string>();int looked=0;
            for(var kid=TreeWalker.RawViewWalker.GetFirstChild(control);kid!=null && looked++<6;kid=TreeWalker.RawViewWalker.GetNextSibling(kid)){
                var k=kid.Current;
                if(!string.IsNullOrWhiteSpace(k.Name))inside.Add(k.Name);
                if(looked==6 && TreeWalker.RawViewWalker.GetNextSibling(kid)!=null)inside.AddRange(["more","parts"]); // Not all of it was read.
            }
            if(OfInside(inside.ToArray()) is {Length:>0} within)return (within,From.Inside);
            if(inside.Count==0 && control.GetCurrentPropertyValue(AutomationElement.LabeledByProperty) is AutomationElement label && OfHelp(label.Current.Name??"") is {Length:>0} tied)return (tied,From.Label);
            return OfId(c.AutomationId??"") is {Length:>0} id?(id,From.Id):("",From.Own);
        }catch(Exception e)when(e is ElementNotAvailableException or InvalidOperationException or COMException or ArgumentException){return ("",From.Own);}
    }
}
