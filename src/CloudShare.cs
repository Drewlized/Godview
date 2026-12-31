using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Automation;

namespace DrewOrbit;

/// <summary>Words that never go to the online AI, whichever switch is on.</summary>
internal static class OnlineShare
{
    internal static bool Secret(string text)=>PrivateText.Details(text) || PrivateText.IsKey(text) || Desktop.NamesOwnSecret(text);
}

// What a window shows leaves this PC only with the second switch in Models, and only when this says so. No clear answer means no.
public static partial class Desktop
{
    static readonly BoundedReader sharing=new();
    /// <param name="target">The window in the picture, not whichever is in front by now.</param>
    /// <param name="all">Every screen is in the picture, so every window counts, not only the one in front.</param>
    internal static async Task<bool> MayLeave(IntPtr target,bool all,CancellationToken token){
        if(!all && (target==IntPtr.Zero || IsIconic(target)))return false;
        IntPtr front=OwnFront()?IntPtr.Zero:Front();
        var windows=(all?Windows():[target,front]).Where(h=>h!=IntPtr.Zero && !IsIconic(h)).Distinct().ToArray();
        if(windows.Length==0)return false;
        foreach(var h in windows){
            // Password managers, sign-in windows, terminals and administrator programs.
            if(!JobAllowed(h))return false;
            if(await Task.Run(()=>JobPrivateWindow(h,token),token)==true)return false;
            if(await sharing.TryRead(_=>HasPassword(h)?"yes":"no",TimeSpan.FromMilliseconds(1500),token)!="no")return false;
        }
        token.ThrowIfCancellationRequested();
        return true;
    }
    static bool HasPassword(IntPtr h){
        try{
            return AutomationElement.FromHandle(h).FindFirst(TreeScope.Descendants,new AndCondition(
                new PropertyCondition(AutomationElement.IsPasswordProperty,true),new PropertyCondition(AutomationElement.IsOffscreenProperty,false)))!=null;
        }catch(Exception e)when(e is ElementNotAvailableException or InvalidOperationException or COMException or ArgumentException or TimeoutException or UnauthorizedAccessException or Win32Exception){
            Debug.WriteLine(e.GetType().Name);return true;
        }
    }
}
