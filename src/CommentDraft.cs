using System;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Automation;
namespace DrewOrbit;
public static partial class Desktop{
    internal static string? CommentText(string q){
        var m=Regex.Match(q,@"(?i)^(?:(?:can|could|would) you |please |orbit,? )*(?:write|type|draft|add|leave) (?:a |this |the )?(?:youtube )?comment(?: on this video)?(?: that says| saying| that reads| with the text|:)\s+(.{1,650})$");
        if(!m.Success)return null;
        string text=m.Groups[1].Value.Trim(' ','"','“','”');
        return text.Length>0 && !Regex.IsMatch(text,@"[\p{Cc}\p{Cf}\p{Zl}\p{Zp}]")?text:null;
    }
    internal static string DraftComment(IntPtr h,string text,CancellationToken ct){
        RequireFocus(h);
        var page=Page(h);var id=WatchId(page);
        if(id.Length==0)return "Open a YouTube video first.";
        AutomationElement[] Fields()=>Controls(page,ControlType.Edit).Where(e=>!e.Current.IsOffscreen && !e.Current.IsPassword && e.Current.IsEnabled && Regex.IsMatch(e.Current.Name,@"(?i)^(?:add a comment|comment|write a comment)[ .…]*$")).ToArray();
        var fields=Fields();
        if(fields.Length==0){
            var buttons=Controls(page,ControlType.Button).Where(e=>!e.Current.IsOffscreen && Regex.IsMatch(e.Current.Name,@"(?i)^add a comment[ .…]*$")).ToArray();
            if(buttons.Length==1){
                ct.ThrowIfCancellationRequested();RequireFocus(h);
                if(WatchId(page)!=id)throw Error("The video changed.");
                Press(buttons[0]);ct.WaitHandle.WaitOne(300);ct.ThrowIfCancellationRequested();fields=Fields();
            }
        }
        if(fields.Length!=1)return "I need one visible, editable YouTube comment box. I didn’t post anything.";
        var field=fields[0];
        if(!field.TryGetCurrentPattern(ValuePattern.Pattern,out var value) || ((ValuePattern)value).Current.IsReadOnly || Val(field)!="")
            return "I couldn’t verify an empty comment field. Your draft is unchanged.";
        ct.ThrowIfCancellationRequested();RequireFocus(h);
        if(WatchId(page)!=id || Val(field)!="" || field.Current.IsOffscreen)throw Error("The comment box changed.");
        ((ValuePattern)value).SetValue(text);
        return Val(field)==text?"Comment drafted. It hasn’t been posted.":"I couldn’t verify the draft. I didn’t post it.";
    }
}
