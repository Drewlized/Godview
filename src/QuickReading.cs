using System;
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
