using System.Text.RegularExpressions;

namespace DrewOrbit;

/// <summary>Which window titles mean a terminal, a system prompt or a system tool.</summary>
internal static class TitleGuard
{
    // These show pages and documents, so their titles can mention anything.
    static bool ShowsDocuments(string process)=>process is "chrome" or "msedge" or "firefox" or "brave" or "opera" or "vivaldi" or
        "winword" or "excel" or "powerpnt" or "acrobat" or "acrord32" or "notepad" or "wordpad" or "explorer" or "vlc" or "spotify";
    internal static bool Protected(string process,string title)
    {
        if(Regex.IsMatch(title,@"(?i)^Run$|^Windows Security$|^Administrator:|\buser account control\b"))return true;
        const string tools="PowerShell|Windows PowerShell|command prompt|terminal|windows terminal|devtools|regedit|registry editor|task manager";
        if(!ShowsDocuments(process))return Regex.IsMatch(title,@"(?i)\b(?:"+tools+@")\b");
        // A browser has its own task manager and developer tools, and a page can be a terminal.
        return Regex.IsMatch(title,@"(?i)^devtools\b|(?:^|\s[-–—|]\s)(?:browser )?(?:"+tools+@")(?=$|\s[-–—|]\s)|\b(?:cloud shell|web terminal|web console)\b");
    }
}
