using System;
using System.Text.RegularExpressions;

namespace DrewOrbit;

/// <summary>How a program is called and how people say it. Pure text rules.</summary>
internal static class AppNames
{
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
}
