using System;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Automation;

namespace DrewOrbit;

// Guards for fixed phrases, which run without a model and so without the second check.
internal static class PhraseGuard
{
    static readonly Regex Words=new(@"\b(?:exit|dismiss|shut|history|forget|timers|reminders|alarms|countdowns|waiting)\b",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    /// <summary>True for a request that closes a window or erases saved data without saying "close" or "delete".</summary>
    internal static bool Lasting(string text)
    {
        if(!Words.IsMatch(text))return false;
        string cmd=Actions.CommandText(text).TrimEnd('.','?','!').ToLowerInvariant();
        return Desktop.CloseGoal(cmd)!=null || TaskHistoryRules.Command(cmd) is "off" or "clear" || DelayCommand.Read(text)?.Action is "cancel-all" or "forget" || cmd is "forget my vocabulary" or "forget saved references";
    }
    // These name a place for ordinary text too, such as a chat box called "Prompt". Typing never presses Enter.
    static readonly string[] ordinary=["address and search","url","prompt","run","execute","script","shell","console","registry"];
    /// <summary>A box for a password, a code or payment details, by its name, help text and identifier.</summary>
    internal static bool Secret(string name,string help,string id)
    {
        // An identifier only counts when the box has no name. "card-comment" is not a bank card.
        string text=string.IsNullOrWhiteSpace(name)?help+" "+id:name+" "+help;
        return Desktop.ProtectedWords(text).Any(w=>!ordinary.Contains(w.ToLowerInvariant()));
    }
}

public static partial class Desktop
{
    internal static string[] ProtectedWords(string text)=>
        Protected.Matches(Regex.Replace(Regex.Replace(text,@"(?<=\p{Ll})(?=\p{Lu})"," "),@"[_\-]+"," ")).Select(m=>m.Value).ToArray();
    /// <summary>Text is selected where the cursor is, so typing there would replace it.</summary>
    internal static bool TextSelected(IntPtr h)
    {
        try{
            var a=AutomationElement.FocusedElement;
            return a!=null && InWindow(h,a) && a.TryGetCurrentPattern(TextPattern.Pattern,out var text) && ((TextPattern)text).GetSelection().Any(r=>r.GetText(1).Length>0);
        }catch(Exception ex)when(ex is ElementNotAvailableException or InvalidOperationException or System.Runtime.InteropServices.COMException){return false;}
    }
}
