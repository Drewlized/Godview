using System;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Automation;

namespace DrewOrbit;

/// <summary>"Type Alex in the name field": the words to write and the one field they go in.</summary>
internal sealed record FieldEntry(string Text,string Field)
{
    // These have their own routes, or no name to look for.
    const string NotAName=@"^(?:text|input|edit|entry|this|that|same|next|previous|first|second|last|other|right|left|top|bottom|empty|correct|search|address|url|location|find|chat|message|comment|reply|dialog)$";
    internal static FieldEntry? Read(string q)
    {
        if(Intent.IsDiscussion(q))return null;
        string said=Actions.CommandText(q).TrimEnd(' ','.','!');
        var m=Regex.Match(said,@"(?i)^(?:type|enter|write|put|insert|fill in)[: ,]+(?<text>.{1,300}) (?:in|into|inside|on) (?:the |my |this )?(?<field>[\p{L}\p{N}][\p{L}\p{N} '&-]{0,38}?) (?:(?:text |input |edit |entry )?(?:field|box))$");
        if(!m.Success)m=Regex.Match(said,@"(?i)^fill (?:in |out )?(?:the |my )(?<field>[\p{L}\p{N}][\p{L}\p{N} '&-]{0,38}?) (?:(?:text |input |edit |entry )?(?:field|box)) with (?<text>.{1,300})$");
        if(!m.Success)return null;
        string raw=m.Groups["text"].Value.Trim(),text=SpokenRepair.Unquote(raw),field=m.Groups["field"].Value.Trim();
        bool quoted=text!=raw;
        if(text.Length==0 || Regex.IsMatch(text,@"[\p{Cc}\p{Cf}\p{Zl}\p{Zp}]") || Regex.IsMatch(field,"(?i)"+NotAName) || Regex.IsMatch(field,@"(?i)\b(?:and|then|or|of|in|on)\b"))return null;
        if(!quoted && Regex.IsMatch(text,@"(?i)^(?:it|this|that|these|those|something|anything|my (?:name|e-?mail|address|phone|number|password).*|the (?:same|date|time).*|a .*)$|\b(?:in|into|inside) the\b|\band (?:then|click|press|submit|send|hit|type|enter)\b"))return null;
        if(PrivateText.Mentions(field) || Regex.IsMatch(field,@"(?i)\b(?:password|passcode|pin|card|cvv|cvc|security|account|iban|ssn|social security|code|token|secret|payment|bank)\b"))return null;
        return new(text,field);
    }
}
public static partial class Desktop
{
    /// <summary>Null when no field has that name, so another route can look. Otherwise what happened.</summary>
    internal static string? TypeInField(IntPtr h,FieldEntry entry,CancellationToken token,Action guard)
    {
        if(h==0 || GetForegroundWindow()!=h)return null;
        string goal="click the "+entry.Field+" field",why="",id="";
        for(int i=0;i<3 && id=="";i++){
            // A page can publish its controls a moment after the first look.
            if(i>0 && token.WaitHandle.WaitOne(200))token.ThrowIfCancellationRequested();
            InspectFor(h,goal,out _,token);
            id=DirectClick(h,goal,out why);
            if(id=="" && why!="")return why;
        }
        if(id=="" && ShowField(h,entry.Field,token)){
            InspectFor(h,goal,out _,token);id=DirectClick(h,goal,out why);
            if(id=="" && why!="")return why;
        }
        if(id=="")return null;
        var view=RequireView(h);
        if(view.Named is not {} field || !Field(field))return null;
        if(!field.Element.TryGetCurrentPattern(ValuePattern.Pattern,out var p) || ((ValuePattern)p).Current.IsReadOnly || field.Element.Current.IsPassword)return "I can’t type in that field.";
        // Words that are already there stay. Replacing them is another request.
        if((((ValuePattern)p).Current.Value??"").Trim().Length>0)return "That field already has something in it. Say “select all”, then what to type, to replace it.";
        guard();token.ThrowIfCancellationRequested();
        Execute(h,"click",id,0,0,token,true,expectedView:view);
        for(int i=0;i<16 && !field.Element.Current.HasKeyboardFocus;i++)if(token.WaitHandle.WaitOne(40))token.ThrowIfCancellationRequested();
        var focus=AutomationElement.FocusedElement;
        if(!field.Element.Current.HasKeyboardFocus || focus==null || !Automation.Compare(focus,field.Element))return "I found the field, but the cursor didn’t go into it.";
        guard();
        // A page that is still scrolling reports the field as out of view for a moment. A refusal has typed nothing.
        for(int i=0;i<4;i++){
            if(InsertFocused(h,entry.Text,token))return "";
            if(token.WaitHandle.WaitOne(150))token.ThrowIfCancellationRequested();
            guard();
        }
        return "I leave that field to you.";
    }
    // A field further down or up the page is there, but out of view. Only the one field with that name is brought in.
    static bool ShowField(IntPtr h,string name,CancellationToken token)
    {
        try{
            var hits=Controls(AutomationElement.FromHandle(h),ControlType.Edit).Where(e=>SameName(name,e.Current.Name??"")).Take(2).ToArray();
            if(hits.Length!=1 || !hits[0].Current.IsOffscreen || !hits[0].TryGetCurrentPattern(ScrollItemPattern.Pattern,out var p))return false;
            token.ThrowIfCancellationRequested();RequireFocus(h);
            ((ScrollItemPattern)p).ScrollIntoView();
            for(int i=0;i<12;i++){if(token.WaitHandle.WaitOne(60))token.ThrowIfCancellationRequested();if(!hits[0].Current.IsOffscreen)return true;}
        }catch(Exception e)when(e is ElementNotAvailableException or InvalidOperationException or System.Runtime.InteropServices.COMException){}
        return false;
    }
    /// <summary>Brings the one button, link or tick box of that name on a web page into view. False when there is none, or several.</summary>
    internal static bool ShowControl(IntPtr h,string label,CancellationToken token)
    {
        if(label.Length<2 || !Browser(h) && !PageApp(h) || GetForegroundWindow()!=h)return false;
        string box=Regex.Match(label,"^(.{2,}) (?:box|tick ?box|check ?box|toggle|switch)$").Groups[1].Value;
        try{
            // The names of a whole page come in one answer. Asking for each on its own takes long.
            var names=new CacheRequest();names.Add(AutomationElement.NameProperty);names.Add(AutomationElement.ControlTypeProperty);
            AutomationElement[] all;
            using(names.Activate())all=Controls(AutomationElement.FromHandle(h),ControlType.Button,ControlType.Hyperlink,ControlType.CheckBox,ControlType.RadioButton);
            var hits=all.Where(e=>{
                string name=e.Cached.Name??"";
                return name.Length>0 && (ExactName(label,name) || box.Length>0 && e.Cached.ControlType==ControlType.CheckBox && ExactName(box,name));
            }).Take(2).ToArray();
            if(hits.Any(e=>e.Current.Name!=e.Cached.Name))return false;
            if(hits.Length!=1 || !hits[0].Current.IsOffscreen || !hits[0].TryGetCurrentPattern(ScrollItemPattern.Pattern,out var p))return false;
            token.ThrowIfCancellationRequested();RequireFocus(h);
            ((ScrollItemPattern)p).ScrollIntoView();
            for(int i=0;i<12;i++){if(token.WaitHandle.WaitOne(60))token.ThrowIfCancellationRequested();if(!hits[0].Current.IsOffscreen)return true;}
        }catch(Exception e)when(e is ElementNotAvailableException or InvalidOperationException or System.Runtime.InteropServices.COMException && e is not InputTakeoverException){}
        return false;
    }
    /// <summary>The browser's own search inside the page, for a page without a search field.</summary>
    internal static string FindOnPage(IntPtr h,string text,CancellationToken token,Action guard)
    {
        if(!Browser(h) || text.Length is <1 or >160 || Regex.IsMatch(text,@"[\p{Cc}\p{Cf}\p{Zl}\p{Zp}]"))return "I couldn’t search this page.";
        guard();token.ThrowIfCancellationRequested();
        Navigate(h,"find",token);
        AutomationElement? box=null;
        for(int i=0;i<25 && box==null;i++){
            if(token.WaitHandle.WaitOne(40))token.ThrowIfCancellationRequested();
            var a=AutomationElement.FocusedElement;
            // The address bar and a field inside the page are also text boxes. Neither is called "find".
            if(a!=null && InWindow(h,a) && a.Current.ControlType==ControlType.Edit && !a.Current.IsPassword &&
               Regex.IsMatch(a.Current.Name+" "+a.Current.AutomationId+" "+a.Current.ClassName,@"(?i)\bfind|findbar"))box=a;
        }
        if(box==null)return "I opened the browser’s search for this page, but couldn’t see its text box. You can type there.";
        guard();token.ThrowIfCancellationRequested();RequireFocus(h);
        if(!Automation.Compare(box,AutomationElement.FocusedElement))throw Error("Focus changed before typing.");
        // The last search is still selected there, so typing replaces it.
        var keys=new System.Collections.Generic.List<Input>{Key(17),Key(65),Key(65,2),Key(17,2)};
        foreach(char ch in text){keys.Add(Key(0,4,ch));keys.Add(Key(0,6,ch));}
        Send(keys.ToArray());
        for(int i=0;i<15;i++){
            if(token.WaitHandle.WaitOne(40))token.ThrowIfCancellationRequested();
            if(box.TryGetCurrentPattern(ValuePattern.Pattern,out var p) && ((ValuePattern)p).Current.Value==text)return "Searching this page for “"+text+"”.";
        }
        return "I typed “"+text+"” in the browser’s search for this page.";
    }
}
