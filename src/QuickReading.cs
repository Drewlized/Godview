using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Automation;

namespace DrewOrbit;

// .NET's reading library puts its own old translators for classic windows in front of the ones Windows has.
// They ask an older program for every part, one message at a time: 5 seconds for one look at LibreOffice Writer,
// against 0.1 with Windows' own. The library sets them once, on its first use, so they are taken out just after.
internal static class QuickReading {
    [UnmanagedFunctionPointer(CallingConvention.Winapi)] delegate IntPtr Translate(IntPtr window,int kind);
    [DllImport("UIAutomationCore.dll")] static extern int UiaRegisterProviderCallback(Translate? translate);
    // Until this is done GODVIEW reads as before, only slower.
    internal static Task Start()=>Task.Run(()=>{
        try{
            _=AutomationElement.RootElement.Current.ProcessId;
            UiaRegisterProviderCallback(null);
        }catch(Exception e) when(e is ElementNotAvailableException or COMException or DllNotFoundException or EntryPointNotFoundException or InvalidOperationException){}
    });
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
