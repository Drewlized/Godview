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
                return !parts.Any(p=>p.Current.ControlType==ControlType.ProgressBar && !p.Current.IsOffscreen) &&
                    parts.Count(p=>p.Current.ControlType==ControlType.Button && p.Current.IsEnabled && !p.Current.IsOffscreen && p.Current.Name.Replace("&","").Trim().Equals("cancel",StringComparison.OrdinalIgnoreCase))==1;
            }catch(Exception e)when(TextGone(e)){return false;}
        });
        // A program that doesn't answer must not hold up "cancel".
        return look.Wait(500) && look.Result;
    }
}
public partial class Popup
{
    bool CancelsBox(string words)=>CancelsBox(words,StopIsForSomethingElse);
    bool CancelsBox(string words,bool other)=>!other && !check && !fieldMode && !standby && mode!=3 && !waiting.Any && watchFor.Count==0 && Navigate.IsChecked==true &&
        System.Text.RegularExpressions.Regex.IsMatch(words.Trim().TrimEnd('.','!'),@"^(?:(?:please|just|ok(?:ay)?),? )*cancel(?: (?:it|that|this))?(?:,? please)?$",System.Text.RegularExpressions.RegexOptions.IgnoreCase|System.Text.RegularExpressions.RegexOptions.CultureInvariant) &&
        // Over a video or a call the word may be somebody else's.
        !(Live && OtherSound.Within(3000)) && Desktop.CancelWaits(Desktop.Target(previous));
}
