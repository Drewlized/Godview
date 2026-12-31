using System;
using System.Text.RegularExpressions;

namespace DrewOrbit;

/// <summary>A download that isn't done yet, by its name.</summary>
internal static class HalfFile
{
    // Browsers write to a file with an ending of its own, and give it its real name at the end.
    static readonly Regex half=new(@"\.(?:crdownload|part|partial|opdownload|download)$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    internal static bool Is(string name)=>half.IsMatch(name);
    internal static string Bare(string name)=>half.Replace(name,"");
    /// <summary>The name it will have, or "" while the browser has not given it one.</summary>
internal static string Whole(string name)
    {
        string bare=Bare(name);
        // Chrome and Edge count the unnamed ones. Firefox makes up eight letters.
        return Regex.IsMatch(bare,@"^\p{L}+ \d{3,}$") || Regex.IsMatch(bare,"^[0-9a-f-]{32,36}$") || name.EndsWith(".part",StringComparison.OrdinalIgnoreCase) && Regex.IsMatch(bare,@"^(?=[^.]*(?:\d|[a-z][A-Z]))[\w-]{8}(?:\.\w{1,5}){0,2}$")?"":bare;
    }
}

/// <summary>
/// The download that the last answer was about, so that "open it" and "put it on the desktop" mean that one.
/// It lasts for the next request only, and it is kept nowhere else.
/// </summary>
internal static class DownloadTalk
{
    static readonly object gate=new();
    static (string Path,DateTime At)? now,next;
    /// <summary>"" when the last answer was about something else.</summary>
    internal static string Path{get{lock(gate)return now is {} n && DateTime.UtcNow-n.At<TimeSpan.FromMinutes(5)?n.Path:"";}}
    internal static bool On=>Path!="";
    internal static void About(string path){lock(gate)next=(path,DateTime.UtcNow);}
    /// <summary>A new request begins.</summary>
    internal static void Turn(){lock(gate){now=next;next=null;}}
}
