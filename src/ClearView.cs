using System;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Interop;
namespace DrewOrbit;
public static partial class Desktop {
    internal static bool OverlapsWindow(nint overlay,nint target) =>
        target!=0 && target!=overlay && IsWindowVisible(target) && !IsIconic(target)
        && Overlap(Bounds(overlay),Bounds(target))>0;
    internal static bool InFront(nint window)=>GetForegroundWindow()==window;
}
internal sealed class ClearView : IDisposable {
    private Window? window;
    readonly nint handle;
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool ShowWindow(nint h,int mode);
    ClearView(Window? w){
        window=w;
        if(w!=null){handle=new WindowInteropHelper(w).Handle;ShowWindow(handle,0);HiddenCover.Note();}
    }
    public static async Task<ClearView> Begin(Window window,nint target,CancellationToken token){
        token.ThrowIfCancellationRequested();
        bool overlaps=window.IsVisible && window.Opacity>0 &&
            Desktop.OverlapsWindow(new WindowInteropHelper(window).Handle,target);
        bool front=overlaps && Desktop.InFront(new WindowInteropHelper(window).Handle);
        var view=new ClearView(overlaps?window:null);
        try {
            // Hiding takes effect at once for clicks and control reads, so only two things
            // still wait: Windows choosing the next window in front, and copies of the
            // screen, which wait in HiddenCover.Settle.
            if(overlaps && front)await Task.Delay(85,token);
            return view;
        } catch {view.Dispose();throw;}
    }
    public void Dispose(){
        var w=window;window=null;
        if(w!=null && w.IsVisible && new WindowInteropHelper(w).Handle==handle)ShowWindow(handle,8);
    }
}
public partial class Popup {
    async Task<T> Uncovered<T>(IntPtr target,CancellationToken token,Func<T> work){
        using var view=await ClearView.Begin(this,target,token);
        var pending=Task.Run(work,token);
        // Restore access to Stop even if a provider hangs.
        if(await Task.WhenAny(pending,Task.Delay(4000,token))!=pending)view.Dispose();
        return await pending.WaitAsync(token);
    }
}


