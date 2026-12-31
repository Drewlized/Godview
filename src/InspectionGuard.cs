using System;
using System.Text.RegularExpressions;

namespace DrewOrbit;
// Deliberately not an InvalidOperationException. Verification loops retry that
// type after transient UI Automation reads and must never retry past a takeover.
internal sealed class InputTakeoverException(string reason,StopReason cause=StopReason.Other):Exception(reason){
    internal StopReason Cause=>cause;
}

// What really stopped a task. The log keeps the reason, the time and the program's
// name. It never keeps a title, an address, typed words or which key was held.
internal enum StopReason{Other,YourInput,UnknownInput,HeldKey,TitleChanged,TargetChanged,Covered,NotInFront,WindowsRefused,PageType,PageNotReady,Administrator,Protected,AppBusy}
internal static class StopReasons{
    // Kept on the exception, because retry loops and tests depend on its exact type.
    internal static InvalidOperationException Mark(InvalidOperationException error,StopReason cause){error.Data[nameof(StopReason)]=cause;return error;}
    internal static StopReason Of(Exception error)=>
        error is InputTakeoverException {Cause:not StopReason.Other} takeover?takeover.Cause:
        error.Data[nameof(StopReason)] is StopReason cause?cause:
        Regex.IsMatch(error.Message,@"(?i)\bcovered\b")?StopReason.Covered:
        Regex.IsMatch(error.Message,@"(?i)\b(?:moved|changed)\b")?StopReason.TargetChanged:StopReason.Other;
    internal static string Label(StopReason cause)=>cause switch{
        StopReason.YourInput=>"mouse or button used",
        StopReason.UnknownInput=>"input without mouse movement",
        StopReason.HeldKey=>"key or button held",
        StopReason.TitleChanged=>"title changed",
        StopReason.TargetChanged=>"page or control changed",
        StopReason.Covered=>"covered",
        StopReason.NotInFront=>"another app in front",
        StopReason.WindowsRefused=>"Windows refused to change apps",
        StopReason.PageType=>"browser's own page",
        StopReason.PageNotReady=>"page not ready",
        StopReason.Administrator=>"administrator app",
        StopReason.Protected=>"protected app",
        StopReason.AppBusy=>"app not accepting input",
        _=>"other"
    };
    internal static string Line(StopReason cause,string program,DateTime at)=>
        $"stopped · {Label(cause)} · {(Regex.IsMatch(program,@"^[\w .+-]{1,40}$")?program:"unknown")} · {at:HH:mm:ss}";
    // Letters and digits are never named, so a message can't repeat what someone types.
    internal static string Held(int key)=>key switch{
        1=>"The left mouse button",2=>"The right mouse button",4=>"The middle mouse button",5 or 6=>"A side mouse button",
        8=>"Backspace",9=>"Tab",13=>"Enter",16 or 160 or 161=>"Shift",17 or 162 or 163=>"Ctrl",18 or 164 or 165=>"Alt",
        20=>"Caps Lock",27=>"Esc",32=>"Space",91 or 92=>"The Windows key",>=112 and <=135=>"F"+(key-111),_=>"A key"
    }+" is held down. Release it, then ask again.";
    internal const string UnknownSource=" If that wasn’t you, another program sent it.";
    internal static InputTakeoverException Input(bool moved,int held,bool? dispatched){
        string end=dispatched switch{true=>" The action may have completed. I stopped before the next step.",false=>" I stopped before the next step.",_=>" I stopped."};
        return held>0?new(Held(held)+(dispatched==true?" The action may have completed.":""),StopReason.HeldKey):
            moved?new("The mouse moved."+end,StopReason.YourInput):
            new("A key press, click or scroll came in while the mouse stayed still."+end+UnknownSource,StopReason.UnknownInput);
    }
}

internal static class InspectionGuard{
    internal static void RequirePointer(System.Drawing.Point expected,System.Drawing.Point? observed){
        if(observed!=expected)
            throw new InputTakeoverException("The pointer moved or became unavailable. I stopped.",StopReason.YourInput);
    }
    internal static void RequireSame(object? expected,object? actual){
        if(expected!=null && !ReferenceEquals(expected,actual))
            throw new InvalidOperationException("The controls changed. Inspect the window again.");
    }
}
