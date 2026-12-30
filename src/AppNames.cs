using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

/// <summary>Rules for apps that install, name or show themselves in an unusual way. Pure text rules.</summary>
internal static class AppNames
{
    const StringComparison Same=StringComparison.OrdinalIgnoreCase;
    // Discord and Spotify install in the person's own folders. Only these exact places count.
    static readonly Dictionary<string,string> DiscordFolders=new(StringComparer.OrdinalIgnoreCase){
        ["Discord"]="Discord",["Discord PTB"]="DiscordPTB",["Discord Canary"]="DiscordCanary"};
    // Windows paths, also when the rules are checked on another system.
    static string Join(params string[] parts)=>string.Join('\\',parts.Select(p=>p.TrimEnd('\\')));
    static string Last(string path)=>path[(path.LastIndexOf('\\')+1)..];
    static string Parent(string path)=>path.LastIndexOf('\\') is >0 and var at?path[..at]:"";

    /// <summary>The program name for a Discord Start menu entry, or null for anything else.</summary>
    internal static string? DiscordProgram(string title,string target,string? arguments,string local)=>
        local.Length>0 && DiscordFolders.TryGetValue(title,out var folder) &&
        target.Equals(Join(local,folder,"Update.exe"),Same) &&
        (arguments??"").Trim().Equals("--processStart "+folder+".exe",Same)?folder+".exe":null;
    internal static bool PersonalSpotify(string title,string target,string? arguments,string roaming)=>
        roaming.Length>0 && title.Equals("Spotify",Same) && target.Equals(Join(roaming,"Spotify","Spotify.exe"),Same) && string.IsNullOrWhiteSpace(arguments);
    /// <summary>Discord moves to a new app-1.0.x folder with each update.</summary>
    internal static bool Versioned(string launcher,string program,string? seen)=>
        launcher.Length>0 && !string.IsNullOrEmpty(seen) && Last(seen).Equals(program,Same) &&
        Regex.IsMatch(Last(Parent(seen)),@"^app-\d+(?:\.\d+)*$",RegexOptions.IgnoreCase) &&
        Parent(Parent(seen)).Equals(Parent(launcher),Same);
    /// <summary>Steam draws its window with a helper program inside its own folder.</summary>
    internal static bool SteamWindow(string name,string target,string? seen)=>
        name=="Steam" && Parent(target).Length>0 && !string.IsNullOrEmpty(seen) && Last(seen).Equals("steamwebhelper.exe",Same) &&
        seen.StartsWith(Parent(target)+"\\bin\\",Same);

    /// <summary>"GIMP" for "GIMP 3.2.8", "7-Zip" for "7-Zip File Manager". Only a number with a dot is a version: "Portal 2" is a name.</summary>
    internal static string WithoutVersion(string name)=>
        Regex.Replace(Regex.Replace(name,@"(?i)(?: \((?:x?64|x86|32|64)[- ]?(?:bit)?\)| (?:version |v)?\d+(?:\.\d+)+)+$",""),@"(?i)(?<=\S{3}) File Manager$","").Trim();
    /// <summary>One spelling for comparing names. A plus is part of the name: Notepad++ is not Notepad.</summary>
    internal static string Key(string name)=>
        Regex.Replace(Regex.Replace(name.ToLowerInvariant(),@"\s*\bplus\b","+"),@"[\s'.\-’]","");
    /// <summary>True when the spoken name is the program's own name.</summary>
    internal static bool SameProgram(string said,string? own)=>
        !string.IsNullOrWhiteSpace(own) && Key(said) is {Length:>=2} key && (key==Key(own) || key==Key(WithoutVersion(own)) || Short(own) is {Length:>0} brief && key==Key(brief));

    /// <summary>"Teams" for "Microsoft Teams" and "Outlook" for "Outlook (new)".</summary>
    internal static string Short(string name)=>
        Regex.Replace(Regex.Replace(WithoutVersion(name),@"(?i)^Microsoft ",""),@"(?i) \((?:new|classic|work or school|personal)\)$","").Trim() is {Length:>2} s && s!=name && Regex.IsMatch(s,@"\p{L}") && !Regex.IsMatch(s,@"(?i)^(?:project|access|news|store|photos|people|movies|solitaire collection|whiteboard|family)$")?s:"";
    // A short name counts only when it means one app.
    internal static string[] ShortNames(string[] names,string[] taken)
    {
        var all=names.Select(Short).ToArray();
        return all.Select(s=>s.Length>0 && all.Count(o=>o.Equals(s,Same))==1 && !names.Concat(taken).Any(n=>n.Equals(s,Same))?s:"").ToArray();
    }

    /// <summary>The program behind a window whose title does not name it, such as a song title.</summary>
    internal static string Behind(string title,string process)
    {
        static string Letters(string s)=>Regex.Replace(s.ToLowerInvariant(),@"[^\p{L}\p{N}]","");
        string name=Letters(process);
        return name.Length<3 || name is "applicationframehost" or "msedgewebview2" or "explorer" or "chrome" or "msedge" ||
            Letters(title).Contains(name)?"":Regex.Replace(process,@"[^\p{L}\p{N} ._-]","");
    }
    internal static string WithoutTag(string title)=>Regex.Replace(title,@"\s*\(app: [^()]*\)$","");
}
