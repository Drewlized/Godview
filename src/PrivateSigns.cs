using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Automation;

namespace DrewOrbit;

// Collects what PrivateWindow needs from a browser's own controls. The page is
// never opened: documents are skipped. Nothing here sends input or takes focus.
public static partial class Desktop
{
    static readonly BoundedReader privateSigns=new();
    internal static async Task<PrivateWindow.Answer> PrivateCheck(IntPtr h,string process,string kind,string title,CancellationToken token,BoundedReader? reader=null){
        if(!PrivateWindow.Applies(process,kind))return PrivateWindow.Answer.Normal;
        PrivateWindow.Signs? signs=null;
        try{signs=await (reader??privateSigns).TryRead(stop=>PrivateSigns(h,stop),TimeSpan.FromMilliseconds(1800),token);}
        catch(Exception e) when(!token.IsCancellationRequested && e is ElementNotAvailableException or InvalidOperationException or COMException or ArgumentException or TimeoutException or UnauthorizedAccessException){}
        return PrivateWindow.Judge(process,title,signs??PrivateWindow.None);
    }
    static PrivateWindow.Signs PrivateSigns(IntPtr h,CancellationToken token){
        string? group=TaskbarGroup(h);
        var roots=new List<string>();string profile="";
        var cache=new CacheRequest();
        foreach(var property in new[]{AutomationElement.NameProperty,AutomationElement.ClassNameProperty,AutomationElement.ControlTypeProperty})cache.Add(property);
        var top=AutomationElement.FromHandle(h).GetUpdatedCache(cache);
        void Look(AutomationElement a){
            string kind=a.Cached.ClassName??"";
            if(kind=="BrowserRootView")roots.Add(a.Cached.Name??"");
            else if(profile=="" && kind.EndsWith("AvatarToolbarButton",StringComparison.Ordinal))profile=a.Cached.Name??"";
        }
        Look(top);
        // The window's own name can only add a mark. It is never proof of a normal
        // window, because Windows may answer with the plain title.
        string outer=top.Cached.Name??"";
        var pending=new Queue<AutomationElement>();pending.Enqueue(top);
        var timer=Stopwatch.StartNew();
        for(int seen=0;pending.Count>0 && seen<400 && timer.ElapsedMilliseconds<1200 && (roots.Count==0 || profile=="");){
            var parent=pending.Dequeue();
            try{
                for(var a=TreeWalker.RawViewWalker.GetFirstChild(parent,cache);a!=null && seen<400 && timer.ElapsedMilliseconds<1200;a=TreeWalker.RawViewWalker.GetNextSibling(a,cache)){
                    token.ThrowIfCancellationRequested();
                    seen++;Look(a);
                    if(a.Cached.ControlType!=ControlType.Document && a.Cached.ClassName!="Chrome_RenderWidgetHostHWND")pending.Enqueue(a);
                }
            }catch(Exception e) when(e is ElementNotAvailableException or InvalidOperationException or COMException or ArgumentException){}
        }
        if(roots.Count>0 && outer.Length>0)roots.Add(outer);
        return new([..roots],profile,group);
    }

    // Firefox gives private windows a taskbar group of their own. "" means that
    // the window has none, and null that Windows didn't answer.
    static string? TaskbarGroup(IntPtr h){
        var id=typeof(IPropertyStore).GUID;
        if(SHGetPropertyStoreForWindow(h,ref id,out var store)!=0 || store==null)return null;
        var value=new PropVariant();
        try{
            var key=new PropertyKey{Format=new("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3"),Id=5};
            if(store.GetValue(ref key,out value)!=0)return null;
            return value.Type==0?"":value.Type==31?Marshal.PtrToStringUni(value.Pointer)??"":null;
        }finally{PropVariantClear(ref value);Marshal.ReleaseComObject(store);}
    }
    [StructLayout(LayoutKind.Sequential,Pack=4)] struct PropertyKey{public Guid Format;public uint Id;}
    [StructLayout(LayoutKind.Sequential)] struct PropVariant{public ushort Type,A,B,C;public IntPtr Pointer,More;}
    [ComImport,Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IPropertyStore{
        [PreserveSig] int GetCount(out uint count);
        [PreserveSig] int GetAt(uint index,out PropertyKey key);
        [PreserveSig] int GetValue(ref PropertyKey key,out PropVariant value);
        [PreserveSig] int SetValue(ref PropertyKey key,ref PropVariant value);
        [PreserveSig] int Commit();
    }
    [DllImport("shell32.dll")] static extern int SHGetPropertyStoreForWindow(IntPtr h,ref Guid id,out IPropertyStore? store);
    [DllImport("ole32.dll")] static extern int PropVariantClear(ref PropVariant value);
}
