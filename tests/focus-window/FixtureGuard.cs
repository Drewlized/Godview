using System;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Forms;

internal static partial class FocusWindow {
    static bool fixture;
    static uint baseline,originalPid;
    static nint original;
    static volatile bool stopped;
    static readonly CancellationTokenSource takeover=new();
    [StructLayout(LayoutKind.Sequential)] struct LastInput { public uint size,time; }
    [StructLayout(LayoutKind.Sequential)] struct Bounds { public int left,top,right,bottom; }
    [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref LastInput data);
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(nint window);
    [DllImport("user32.dll")] static extern bool GetWindowRect(nint h,out Bounds bounds);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(nint h);
    [DllImport("user32.dll")] static extern bool IsIconic(nint h);
    [DllImport("user32.dll")] static extern nint GetShellWindow();
    [DllImport("shell32.dll")] static extern int SHQueryUserNotificationState(out int state);
    [DllImport("ntdll.dll")] static extern int NtQueryInformationProcess(nint process,int info,[Out] nint[] data,int size,out int returned);
    static uint InputTick(){
        var info=new LastInput{size=(uint)Marshal.SizeOf<LastInput>()};
        if(!GetLastInputInfo(ref info))throw new InvalidOperationException("Cannot verify idle time.");
        return info.time;
    }
    static bool Blocked(){
        if(SHQueryUserNotificationState(out var state)!=0 || state!=5)return true;
        var h=GetForegroundWindow();
        if(h==0 || h==GetShellWindow())return false;
        if(!GetWindowRect(h,out var r))return true;
        var b=Screen.FromHandle(h).Bounds;
        return r.left<=b.Left && r.top<=b.Top && r.right>=b.Right && r.bottom>=b.Bottom;
    }
    static void Check(){
        if(!fixture)return;
        if(stopped || InputTick()!=baseline || Blocked()){
            stopped=true;
            takeover.Cancel();
            throw new OperationCanceledException("Test stopped on desktop activity or blocked notification state.");
        }
    }
    static async Task StartIdle(){
        if(!Environment.UserInteractive || Screen.AllScreens.Length<2)throw new Exception("Two interactive displays required");
        baseline=InputTick();
        while(unchecked((uint)Environment.TickCount-baseline)<5000){Check();await Task.Delay(100);}
        Check();
        original=GetForegroundWindow();
        if(original==0 || GetWindowThreadProcessId(original,out originalPid)==0)throw new Exception("No initial foreground window");
    }
    static void Restore(){
        if(!fixture || stopped || original==0 || !IsWindowVisible(original) || IsIconic(original))return;
        if(GetWindowThreadProcessId(original,out uint pid)==0 || pid!=originalPid || GetForegroundWindow()==original)return;
        Check();
        if(!SetForegroundWindow(original))Log("RESTORE Windows declined foreground restoration");
    }
    static void CheckParent(uint expected){
        using var self=Process.GetCurrentProcess();
        nint[] info=new nint[6];
        if(NtQueryInformationProcess(self.Handle,0,info,info.Length*nint.Size,out int n)!=0 ||
            n!=info.Length*nint.Size || info[5]!=(nint)expected)throw new Exception("Unverified fixture parent");
        using var parent=Process.GetProcessById(checked((int)expected));
        if(parent.SessionId!=self.SessionId || parent.StartTime>self.StartTime ||
           !string.Equals(parent.MainModule?.FileName,Environment.ProcessPath,StringComparison.OrdinalIgnoreCase))
            throw new Exception("Wrong fixture executable or session");
        Check();
    }
    static System.Threading.Timer? WatchInput(Process? driver){
        if(!fixture)return null;
        return new System.Threading.Timer(_=>{
            try{Check();}catch{
                stopped=true;
                takeover.Cancel();
                try{if(driver!=null && !driver.HasExited)driver.Kill();}catch(InvalidOperationException){}
            }
        },null,0,30);
    }
}
