using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

// Remembers which open browser windows are private, so a reply can stay off them
// without waiting. A window never changes between normal and private. Asking a
// browser can take over a second, so it happens once per window, in the background.
public static partial class Desktop{
    // Own reader: a question about a window must not find the shared one busy.
    static readonly BoundedReader replySigns=new();
    static readonly Dictionary<(IntPtr Window,uint Process),(bool Private,long Again)> privateKnown=new();
    static int privateChecking;
    static (IntPtr,uint) WindowKey(IntPtr h){GetWindowThreadProcessId(h,out uint pid);return (h,pid);}
    static bool KnownPrivate(IntPtr h){lock(privateKnown)return privateKnown.TryGetValue(WindowKey(h),out var known) && known.Private;}
    /// <summary>For everything that is written down about what the person does. A browser window counts as private until it is
    /// known to be normal. Never waits: a missing line in the history costs less than a private one in it.</summary>
    internal static bool KeepsNothing(IntPtr h){
        if(h==IntPtr.Zero || !Browser(h))return false;
        if(privateTitle.IsMatch(Name(h)))return true;
        lock(privateKnown)return !(privateKnown.TryGetValue(WindowKey(h),out var known) && !known.Private && known.Again==long.MaxValue);
    }
    // For questions about the screen, which are read before the question has ended. No proof
    // that a browser window is normal counts as private. Asked once for each window.
    internal static async Task<bool> MayBePrivate(IntPtr h,CancellationToken token){
        if(!Browser(h))return false;
        if(privateTitle.IsMatch(Name(h)))return true;
        var key=WindowKey(h);
        lock(privateKnown)if(privateKnown.TryGetValue(key,out var known) && Environment.TickCount64<=known.Again && (known.Private || known.Again==long.MaxValue))return known.Private;
        var answer=await PrivateCheck(h,ProcessName(key.Item2),"",Name(h),token,screenSigns);
        if(answer!=PrivateWindow.Answer.Unsure)lock(privateKnown)privateKnown[key]=(answer==PrivateWindow.Answer.Private,long.MaxValue);
        return answer!=PrivateWindow.Answer.Normal;
    }
    static readonly BoundedReader screenSigns=new();
    // Called when a request starts. Costs nothing when every window is known.
    internal static async void CheckPrivate(){
        if(Interlocked.Exchange(ref privateChecking,1)!=0)return;
        try{
            var open=Windows().Where(h=>!IsIconic(h) && Browser(h)).Select(h=>(Window:h,Key:WindowKey(h))).ToArray();
            lock(privateKnown){
                foreach(var gone in privateKnown.Keys.Where(k=>!IsWindow(k.Window)).ToArray())privateKnown.Remove(gone);
                open=open.Where(w=>!privateKnown.TryGetValue(w.Key,out var known) || Environment.TickCount64>known.Again).ToArray();
            }
            foreach(var (h,key) in open){
                var answer=await PrivateCheck(h,ProcessName(key.Item2),"",Name(h),CancellationToken.None,replySigns);
                // Unsure is asked again later, but not at every request.
                lock(privateKnown)privateKnown[key]=(answer==PrivateWindow.Answer.Private,answer==PrivateWindow.Answer.Unsure?Environment.TickCount64+60000:long.MaxValue);
            }
        }catch(Exception e) when(e is ArgumentException or InvalidOperationException or Win32Exception or ExternalException or TimeoutException){
            Trace.WriteLine("Private window check failed: "+e.GetType().Name);
        }finally{Volatile.Write(ref privateChecking,0);}
    }
}
