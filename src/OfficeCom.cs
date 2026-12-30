using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.CSharp.RuntimeBinder;

namespace DrewOrbit;

public static partial class Desktop
{
    /// <summary>The program's own object for a window, found through the child windows with these class names.</summary>
    internal static object? OfficeWindow(IntPtr h,params string[] parts)
    {
        foreach(string part in parts)if((h=PartOf(h,0,part,null))==0)return null;
        Guid dispatch=new("00020400-0000-0000-C000-000000000046");
        return AccessibleObjectFromWindow(h,0xFFFFFFF0,ref dispatch,out object? found)==0?found:null;
    }
}

/// <summary>Calls into one Office program. Every call must run on an STA thread.</summary>
internal sealed class OfficeCom(string app,string busy)
{
    [DllImport("ole32.dll",CharSet=CharSet.Unicode)] static extern int CLSIDFromProgID(string name,out Guid id);
    [DllImport("oleaut32.dll")] static extern int GetActiveObject(ref Guid id,IntPtr reserved,[MarshalAs(UnmanagedType.IUnknown)] out object? found);
    internal static bool Installed(string id)=>Type.GetTypeFromProgID(id)!=null;
    /// <summary>The copy that already runs, or null. It never starts one.</summary>
    internal static object? Running(string id)=>CLSIDFromProgID(id,out Guid clsid)==0 && GetActiveObject(ref clsid,0,out object? found)==0?found:null;

    /// <summary>For looking, and for a change that a refused call did not make.</summary>
    internal T Do<T>(Func<T> work)
    {
        for(int i=0;;i++)
            try{return work();}
            // Turned away, because a box is open or it is busy. Such a call did nothing.
            catch(COMException e)when((uint)e.HResult is 0x80010001 or 0x8001010A or 0x800AC472){if(i>=12)throw new InvalidOperationException(busy);Thread.Sleep(150);}
            catch(COMException e)when((uint)e.HResult is 0x800706BA or 0x800706BE or 0x80010108){throw new InvalidOperationException(app+" was closed.");}
            catch(COMException){throw new InvalidOperationException(app+" didn’t allow that here.");}
            catch(RuntimeBinderException){throw new InvalidOperationException($"This version of {app} can’t do that.");}
    }
    internal void Do(Action work)=>Do(()=>{work();return 0;});
    /// <summary>For what comes after a change. A failure here must not sound as if nothing happened, and must not repeat the change.</summary>
    internal T Then<T>(string done,Func<T> work){try{return Do(work);}catch(InvalidOperationException e){throw new ChangedAnyway(done+" "+e.Message);}}
}
