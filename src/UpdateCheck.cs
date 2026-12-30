using System;
using System.Linq;
using System.Threading;
using System.Windows.Automation;
namespace DrewOrbit;
public static partial class Desktop{
    internal static bool UpdateCheck(string q)=>Actions.CommandText(q).TrimEnd('.','?','!').ToLowerInvariant() is
        "check for update" or "click check for update" or "click on check for update" or "press check for updates" or "check for updates" or "check for windows updates" or "check for windows update" or "click check for updates" or "click on check for updates" or "see if there are any windows updates";
    // The scan button can only be pressed there. From anywhere else the page has to open first.
    internal static bool InSettings(IntPtr h){
        try{return h!=0 && IsSettings(ProcessName(Check(h)),Name(h));}
        catch(InvalidOperationException){return false;}
    }
    internal static bool UpdateButton(string name,bool enabled,bool visible,bool toggle)=>enabled&&visible&&!toggle&&
        string.Equals(name.Trim(),"Check for updates",StringComparison.OrdinalIgnoreCase);
    internal static string ScanWindows(IntPtr h,CancellationToken token){
        if(h==0||!IsSettings(ProcessName(Check(h)),Name(h)))return "Bring Windows Update to the front so I can check there.";
        token.ThrowIfCancellationRequested();
        GetWindowThreadProcessId(GetForegroundWindow(),out uint active);
        if(active==Environment.ProcessId)Focus(h);
        RequireFocus(h);
        var idle=Measure();
        var root=AutomationElement.FromHandle(h);
        string[] Labels()=>Controls(root,ControlType.Text,ControlType.Header).Where(x=>!x.Current.IsOffscreen).Select(x=>Words(x.Current.Name)).ToArray();
        bool Busy(string[] labels)=>labels.Any(x=>x=="checking for updates");
        AutomationElement[] Buttons()=>Controls(root,ControlType.Button).Where(x=>UpdateButton(x.Current.Name,x.Current.IsEnabled,!x.Current.IsOffscreen&&!x.Current.BoundingRectangle.IsEmpty,x.TryGetCurrentPattern(TogglePattern.Pattern,out _))).ToArray();
        token.ThrowIfCancellationRequested();
        var labels=Labels();
        if(!labels.Contains("windows update"))return "Open the Windows Update page in Settings first.";
        if(Busy(labels))return "Windows is already checking for updates.";
        var buttons=Buttons();
        if(buttons.Length!=1)return buttons.Length==0?"Check for updates is unavailable. I left other update options alone.":"I found multiple update checks and stopped.";
        var b=buttons[0];if(ProcessName((uint)b.Current.ProcessId)!="systemsettings")return "The update button is not owned by Windows Settings.";var area=b.Current.BoundingRectangle;
        if(!b.TryGetCurrentPattern(InvokePattern.Pattern,out var invoke))return "Windows did not expose an action for Check for updates.";
        var point=ActionPoint(b);
        if(!InWindow(h,b) || !Receives(b,point))return "I found Check for updates, but another window or control covers it.";
        MovePointer(h,point,token);var current=Buttons();
        if(current.Length!=1||!Automation.Compare(current[0],b)||area!=b.Current.BoundingRectangle||!Receives(b,point))return "The update button moved or is covered.";
        idle.RequireUnchanged();RequireFocus(h);token.ThrowIfCancellationRequested();
        ((InvokePattern)invoke).Invoke();
        for(int i=0;i<20;i++){
            if(token.WaitHandle.WaitOne(150))token.ThrowIfCancellationRequested();
            if(Target(0)!=h)break;
            try{if(Busy(Labels()))return "Windows is checking for updates.";}
            catch(ElementNotAvailableException){break;}
        }
        return "I pressed Check for updates once. I couldn’t confirm the scan started.";
    }
}




