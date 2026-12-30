using System.Text.RegularExpressions;

namespace DrewOrbit;

/// <summary>"Show the desktop" and "minimize everything", and putting the windows back. "Open Desktop" still opens the folder.</summary>
internal static class DesktopRequest
{
    /// <summary>True shows the desktop, false brings the windows back.</summary>
    internal static bool? Read(string text)
    {
        if(text.Length>80 || text.IndexOfAny(['"','“','”'])>=0 || WindowsControl.OnlyAsks(text))return null;
        string q=Regex.Replace(WindowsSettings.RequestWords(text),"^(?:(?:can|could|would|will) you|go ahead and|ok|okay|now|orbit|godview) (?:please |just )?","");
        const string all="(?:everything|all(?: of)?(?: (?:the|my|open|these))*(?: open)? (?:windows|apps)|all of them|all windows|every window|(?:all )?my windows)";
        if(Regex.IsMatch(q,$"^(?:show(?: me)?|go to|take me to|get me to) (?:the |my )?desktop$|^minimi[sz]e {all}$|^hide {all}$"))return true;
        if(Regex.IsMatch(q,$"^(?:restore|unminimi[sz]e|unhide|bring back|show) {all}(?: again)?$|^bring {all} back$|^put {all} back$") && !Regex.IsMatch(q,"^show everything"))return false;
        return null;
    }
}
