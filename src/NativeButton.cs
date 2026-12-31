using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Automation;
namespace DrewOrbit;
public static partial class Desktop {
    [DllImport("user32.dll",EntryPoint="SendMessageTimeoutW",SetLastError=true)]
    static extern nint ButtonMessage(nint window,uint message,nint wParam,nint lParam,uint flags,uint timeout,out nuint result);
    [DllImport("user32.dll",EntryPoint="GetWindowLongW")]
    static extern int NativeStyle(nint window,int field);
    static bool NativeButton(nint host,AutomationElement element,CancellationToken token,Action finalCheck){
        nint child=element.Current.NativeWindowHandle;
        if(child==0 || child==host)return false;
        var name=new StringBuilder(256);
        if(GetClassName(child,name,name.Capacity)==0)return false;
        var cls=name.ToString();
        var style=NativeStyle(child,-16);
        if(!(cls.Equals("Button",StringComparison.OrdinalIgnoreCase) || cls.StartsWith("WindowsForms10.BUTTON.",StringComparison.OrdinalIgnoreCase)) ||
            (style&0x40000000)==0 || (style&15) is not (0 or 1 or 11) ||
            ((style&15)==11 && !cls.StartsWith("WindowsForms10.BUTTON.",StringComparison.OrdinalIgnoreCase)))return false;
        GetWindowThreadProcessId(host,out var pid);
        GetWindowThreadProcessId(child,out var childPid);
        if(pid==0 || childPid!=pid || GetAncestor(child,2)!=host ||
            !Automation.Compare(element,AutomationElement.FromHandle(child)) || !element.Current.IsEnabled || element.Current.IsOffscreen)
            throw Error("The button changed. I stopped.");
        finalCheck();
        token.ThrowIfCancellationRequested();
        // A button that opens a dialog doesn't answer until that dialog closes. The dialog is the answer.
        uint thread=GetWindowThreadProcessId(host,out _);
        var before=Dialogs(thread);
        var press=Task.Run(()=>ButtonMessage(child,0x00f5,0,0,0x22,1200,out _)!=0);
        bool Opened()=>!IsWindowEnabled(host) || Dialogs(thread).Except(before).Any();
        while(!press.Wait(30))if(Opened())return true;
        if(!press.Result && !Opened())
            throw Error("Windows did not acknowledge the button. It may have activated. I did not retry.");
        return true;
    }
    // The same for a button that is pressed through its accessible action: some programs answer only when
    // the dialog that it opened closes. Waiting for that would hold the task, and keep GODVIEW hidden, until then.
    static void PressAndSee(nint host,Action press,int patience=8000){
        uint thread=GetWindowThreadProcessId(host,out _);
        var before=Dialogs(thread);
        bool enabled=IsWindowEnabled(host);
        var work=Task.Run(press);
        bool Opened()=>enabled && !IsWindowEnabled(host) || Dialogs(thread).Except(before).Any();
        for(long limit=Environment.TickCount64+patience;Task.WaitAny([work],30)<0;){
            if(Opened()){_=work.ContinueWith(t=>t.Exception,TaskContinuationOptions.OnlyOnFaulted);return;}
            if(Environment.TickCount64>limit){
                _=work.ContinueWith(t=>t.Exception,TaskContinuationOptions.OnlyOnFaulted);
                throw Error("The app did not acknowledge the button. It may have activated. I did not retry.");
            }
        }
        work.GetAwaiter().GetResult();
    }
    // Titled windows of one thread. Tooltips and menus have no title bar.
    static HashSet<IntPtr> Dialogs(uint thread){
        var found=new HashSet<IntPtr>();
        EnumThreadWindows(thread,(h,_)=>{if(IsWindowVisible(h) && (NativeStyle(h,-16)&0xC00000)==0xC00000)found.Add(h);return true;},IntPtr.Zero);
        return found;
    }
    [DllImport("user32.dll")] static extern bool EnumThreadWindows(uint thread,Visit callback,IntPtr data);
}
