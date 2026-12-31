using System;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Windows.Automation;

namespace DrewOrbit;

// .NET's reading library puts its own old translators for classic windows in front of the ones Windows has, for the
// whole process. In a few programs they ask for every part one message at a time: 5 seconds for one look at
// LibreOffice Writer, against 0.1 with Windows' own. Elsewhere the two are equally fast, and the old ones name more.
// So they are set aside only while GODVIEW works in a program that needs it, and put back after.
internal static class QuickReading {
    [DllImport("UIAutomationCore.dll")] static extern int UiaRegisterProviderCallback(IntPtr translate);
    static readonly object turn=new();
    static Delegate? kept;static IntPtr old;static bool looked,quick;
    // LibreOffice, Qt programs such as VLC and OBS, and Paint.
    internal static bool Slow(string kind)=>kind.StartsWith("SAL",StringComparison.Ordinal) || Regex.IsMatch(kind,@"^Qt\d+Q") || kind=="MSPaintApp";
    internal static void For(string kind){
        bool want=Slow(kind);
        lock(turn){
            if(want==quick)return;
            try{
                if(!looked){
                    looked=true;
                    // The library's own translators. Without a way to put them back, nothing is changed.
                    var core=typeof(AutomationElement).Assembly.GetType("MS.Internal.Automation.UiaCoreApi");
                    if(core?.GetField("_gchandle",BindingFlags.NonPublic|BindingFlags.Static)?.GetValue(null) is GCHandle {IsAllocated:true} handle && handle.Target is Delegate own){kept=own;old=Marshal.GetFunctionPointerForDelegate(own);}
                }
                if(old==IntPtr.Zero)return;
                UiaRegisterProviderCallback(want?IntPtr.Zero:old);quick=want;
            }catch(Exception e) when(e is DllNotFoundException or EntryPointNotFoundException or TypeInitializationException or FieldAccessException or ArgumentException or InvalidOperationException){}
        }
    }
}

public static partial class Desktop {
    [DllImport("user32.dll",EntryPoint="SendMessageTimeoutW")] static extern nint AskSelection(IntPtr h,uint message,out int from,out int to,uint how,uint limit,out nint result);
    /// <summary>Whether text is marked in this box, so that typing would replace it. Null when nothing can tell.</summary>
    internal static bool? HasSelection(AutomationElement a)=>
        a.TryGetCurrentPattern(TextPattern.Pattern,out var text)?((TextPattern)text).GetSelection().Any(r=>r.GetText(1).Length>0):
        ClassicRange(a) is {} range?range.To>range.From:null;
    // Windows' own reader gives a classic text box a value but no marked text. The box itself knows. A box that does not answer counts as marked.
    static (int From,int To)? ClassicRange(AutomationElement a){
        IntPtr box=a.Current.NativeWindowHandle;
        if(box==IntPtr.Zero || !AutomationClass(box).Contains("edit",StringComparison.OrdinalIgnoreCase))return null;
        return AskSelection(box,0xB0,out int from,out int to,2,300,out _)==0?(0,1):(from,to);
    }
    /// <summary>The marked words in a classic text box, or null.</summary>
    internal static string? ClassicSelection(AutomationElement a){
        if(a.Current.IsPassword || AutomationClass(a.Current.NativeWindowHandle).Contains("rich",StringComparison.OrdinalIgnoreCase) || ClassicRange(a) is not {} range ||
            !a.TryGetCurrentPattern(ValuePattern.Pattern,out var v))return null;
        string all=((ValuePattern)v).Current.Value??"";
        return range.From>=0 && range.To>range.From && range.To<=all.Length?all[range.From..range.To]:null;
    }
}
