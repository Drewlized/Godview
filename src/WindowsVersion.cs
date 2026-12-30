using System;
using System.Text.RegularExpressions;

namespace DrewOrbit;

/// <summary>"Which version of Windows do I have": read from this PC, not guessed by a model.</summary>
internal static class WindowsVersion
{
    internal static bool Asked(string q)=>q.Length<120 && Regex.IsMatch(WindowsSettings.RequestWords(q),
        // "What windows do I have" can also mean the open windows, so the word version has to be there.
        "^(?:(?:tell me|can you tell me|do you know) )?(?:what|which|whats)(?: is)? (?:the |my )?(?:version of windows|windows version)(?: (?:do i have|have i got|am i (?:on|using|running)|is (?:this|installed)|(?:does|is) (?:this|my) (?:pc|computer|laptop)(?: (?:have|run|running|on|using))?|i have|im (?:on|using|running)))?$");
    /// <summary>Windows 11 still calls itself Windows 10 in the registry. Its build number, 22000 or later, tells them apart.</summary>
    internal static string? Say(string product,string release,string build,string revision)
    {
        if(!int.TryParse(build,out int number) || !product.StartsWith("Windows ",StringComparison.Ordinal))return null;
        if(number>=22000)product=Regex.Replace(product,"^Windows 10(?= |$)","Windows 11");
        return "You have "+product+(release.Length>0?", version "+release:"")+" (build "+build+(revision.Length>0?"."+revision:"")+").";
    }
    internal static string? Here()
    {
        using var key=Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion");
        string Of(string name)=>key?.GetValue(name)?.ToString()??"";
        return Say(Of("ProductName"),Of("DisplayVersion"),Of("CurrentBuildNumber"),Of("UBR"));
    }
}
