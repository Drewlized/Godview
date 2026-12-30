using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Automation;

namespace DrewOrbit;

public static partial class Desktop
{
    // Call before typing. The result records the change once the keys are sent.
    static Action<string> TypingRecord(IntPtr h,AutomationElement field){
        const string say="typed text";
        ValuePattern? pattern=null;string before="";string? look=null;
        try{
            if(field.TryGetCurrentPattern(ValuePattern.Pattern,out var found) && !((ValuePattern)found).Current.IsReadOnly){
                before=((ValuePattern)found).Current.Value??"";
                look=Look(field);
                if(before.Length<=20000 && look!=null)pattern=(ValuePattern)found;
            }
        }catch(Exception e)when(e is ElementNotAvailableException or InvalidOperationException or System.Runtime.InteropServices.COMException){}
        return typed=>UndoLog.Add(pattern==null?new("none",say,Why:"say “press undo” in that app"):new("text",say){Back=_=>Task.Run(()=>{
            try{
                Check(h);
                if(field.Current.IsPassword || !field.Current.IsEnabled || pattern.Current.IsReadOnly)return "that field can’t be changed now";
                if(UndoText.Blocked(before,typed,pattern.Current.Value??"") is string why)return why;
                // Plain text would drop bold words or pictures that were added since.
                if(Look(field)!=look)return "that field has formatting I could lose";
                pattern.SetValue(before);
                for(int i=0;i<20;i++){if((pattern.Current.Value??"")==before)return null;Thread.Sleep(50);}
                return "the app didn’t accept the old text";
            }catch(Exception e)when(e is ElementNotAvailableException or InvalidOperationException or ArgumentException or System.Runtime.InteropServices.COMException){return "that field is gone";}
        })});
    }
    // One style for all the text and nothing placed inside it. Null when it is mixed.
    static string? Look(AutomationElement field){
        if(!field.TryGetCurrentPattern(TextPattern.Pattern,out var found))return "";
        var all=((TextPattern)found).DocumentRange;
        if(all.GetChildren().Length>0)return null;
        var style=new List<string>();
        foreach(var part in new[]{TextPattern.FontNameAttribute,TextPattern.FontSizeAttribute,TextPattern.FontWeightAttribute,TextPattern.IsItalicAttribute,
            TextPattern.UnderlineStyleAttribute,TextPattern.StrikethroughStyleAttribute,TextPattern.ForegroundColorAttribute,TextPattern.BackgroundColorAttribute}){
            var value=all.GetAttributeValue(part);
            if(value==TextPattern.MixedAttributeValue)return null;
            style.Add(value==AutomationElement.NotSupported?"":value?.ToString()??"");
        }
        return string.Join("|",style);
    }
}
