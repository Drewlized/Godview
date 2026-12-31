using System;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Automation;

namespace DrewOrbit;

// "Cancel" stops GODVIEW. With nothing to stop, and a box of a program waiting in front with its own Cancel button, it means that button.
public static partial class Desktop
{
    /// <summary>A box that keeps its program waiting, with exactly one Cancel. Something that is still running, such as a copy, stays out:
    /// a word that was heard wrong must not end it.</summary>
    internal static bool CancelWaits(IntPtr h)
    {
        var owner=GetWindow(h,4);
        if(owner==IntPtr.Zero || IsWindowEnabled(owner) || !IsWindowVisible(h))return false;
        var look=Task.Run(()=>{
            try{
                var parts=Controls(AutomationElement.FromHandle(h),ControlType.Button,ControlType.ProgressBar);
                return (FileBox(h) || !parts.Any(p=>p.Current.ControlType==ControlType.ProgressBar && !p.Current.IsOffscreen)) &&
                    parts.Count(CancelButton)==1;
            }catch(Exception e)when(TextGone(e)){return false;}
        });
        // A program that doesn't answer must not hold up "cancel".
        return look.Wait(500) && look.Result;
    }
    /// <summary>Windows' own window for opening or saving a file. Its bar only says that a folder is being read, and the files it lists say nothing about it.</summary>
    static bool FileBox(IntPtr h)=>FindWindowEx(h,IntPtr.Zero,"DUIViewWndClassName",null)!=IntPtr.Zero;
    static bool CancelButton(AutomationElement a)=>a.Current.ControlType==ControlType.Button && a.Current.IsEnabled && !a.Current.IsOffscreen && a.Current.Name.Replace("&","").Trim().Equals("cancel",StringComparison.OrdinalIgnoreCase);
    /// <summary>The Cancel of a box where it only throws the box away, so that no question is needed. Null for everything else.</summary>
    static AutomationElement? HarmlessCancel(IntPtr h)
    {
        try{
            var owner=GetWindow(h,4);
            if(owner==IntPtr.Zero || IsWindowEnabled(owner) || !IsWindowVisible(h) || Browser(h))return null;
            if(FileBox(h))return Controls(AutomationElement.FromHandle(h),ControlType.Button).Where(CancelButton).ToArray() is {Length:1} only?only[0]:null;
            // What lies in a list, such as names of files, says nothing about the box.
            var parts=Controls(AutomationElement.FromHandle(h),ControlType.Button,ControlType.Text,ControlType.Group,ControlType.CheckBox,ControlType.RadioButton,ControlType.ProgressBar,ControlType.Document,ControlType.Hyperlink,ControlType.Edit,ControlType.Custom,ControlType.ComboBox,ControlType.Slider);
            if(parts.Length>600 || parts.Any(p=>p.Current.ControlType==ControlType.ProgressBar && !p.Current.IsOffscreen || p.Current.ControlType==ControlType.Document && Val(p).Contains("://")))return null;
            var cancel=parts.Where(CancelButton).ToArray();
            var fields=parts.Where(p=>(p.Current.ControlType==ControlType.Edit || p.Current.ControlType==ControlType.Document) && !p.Current.IsOffscreen && !p.Current.IsPassword)
                .Select(p=>new CancelField(p.Current.Name,Typed(p),p.TryGetCurrentPattern(ValuePattern.Pattern,out var v) && ((ValuePattern)v).Current.IsReadOnly)).ToArray();
            // A grey OK is what a job that is still running shows.
            return cancel.Length==1 && CancelRule.OnlyClosesTheBox(Name(h),
                parts.Where(p=>p.Current.ControlType==ControlType.Button && !p.Current.IsOffscreen && p.Current.IsEnabled).Select(p=>p.Current.Name).ToArray(),parts.Select(p=>p.Current.Name).ToArray(),fields,
                    fields.Any(f=>!f.ReadOnly) || parts.Any(p=>!p.Current.IsOffscreen && (p.Current.ControlType==ControlType.CheckBox || p.Current.ControlType==ControlType.RadioButton || p.Current.ControlType==ControlType.ComboBox || p.Current.ControlType==ControlType.Slider)))?cancel[0]:null;
        }catch(Exception e)when(TextGone(e)){return null;}
    }
    /// <summary>What stands in a field. Only as much as the rule needs.</summary>
    static string Typed(AutomationElement a){
        if(a.TryGetCurrentPattern(ValuePattern.Pattern,out var value) && ((ValuePattern)value).Current.Value is {Length:>0} text)return text;
        return a.TryGetCurrentPattern(TextPattern.Pattern,out var words)?((TextPattern)words).DocumentRange.GetText(CancelRule.MuchText+50):"";
    }
    internal static bool CancelIsHarmless(IntPtr h){var look=Task.Run(()=>HarmlessCancel(h)!=null);return look.Wait(1500) && look.Result;}
    internal static string PressCancel(IntPtr h,Action ready,System.Threading.CancellationToken token)
    {
        Check(h);string title=Name(h);
        var button=HarmlessCancel(h)??throw Error("That window just changed. Please ask again.",StopReason.TargetChanged);
        token.ThrowIfCancellationRequested();ready();
        if(!button.TryGetCurrentPattern(InvokePattern.Pattern,out var press))return "I couldn’t press Cancel there.";
        PressThrough(h,((InvokePattern)press).Invoke,token);
        for(long end=Environment.TickCount64+2000;Environment.TickCount64<end;System.Threading.Thread.Sleep(40)){
            if(!IsWindowVisible(h))return title==""?"Cancelled.":$"Cancelled. “{title}” is closed.";
            if(!IsWindowEnabled(h))return "I pressed Cancel. Another question came up there.";
        }
        return "I pressed Cancel, but the window is still open.";
    }
}
public partial class Popup
{
    async Task<string?> CancelTurn(string q,IntPtr target,System.Threading.CancellationToken token)=>
        CancelRule.Asked(q) && await Task.Run(()=>Desktop.CancelIsHarmless(target),token)?await Everyday(q,null,"Press Cancel in this window?","Press",async ct=>{
            await TaskCheckpoint(ct);RequireReadyToDispatch();State(2,"Acting");
            return await Task.Run(()=>Desktop.PressCancel(target,RequireReadyToDispatch,ct),ct);
        },token):null;
    bool CancelsBox(string words)=>CancelsBox(words,StopIsForSomethingElse);
    bool CancelsBox(string words,bool other)=>!other && !check && !fieldMode && !standby && mode!=3 && !waiting.Any && watchFor.Count==0 && Navigate.IsChecked==true &&
        System.Text.RegularExpressions.Regex.IsMatch(words.Trim().TrimEnd('.','!'),@"^(?:(?:please|just|ok(?:ay)?),? )*cancel(?: (?:it|that|this))?(?:,? please)?$",System.Text.RegularExpressions.RegexOptions.IgnoreCase|System.Text.RegularExpressions.RegexOptions.CultureInvariant) &&
        // Over a video or a call the word may be somebody else's.
        !(Live && OtherSound.Within(3000)) && Desktop.CancelWaits(Desktop.Target(previous));
}
