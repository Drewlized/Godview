using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;

namespace DrewOrbit;

// People know a program by the name it gives itself, not by its file: "LibreOffice", never "soffice.bin".
public static partial class Desktop
{
    static readonly ConcurrentDictionary<string,string> described=new(StringComparer.OrdinalIgnoreCase);
    static string Description(string path)
    {
        if(path.Length==0)return "";
        if(described.TryGetValue(path,out var known))return known;
        string name="";
        try{name=PlainDescription(FileVersionInfo.GetVersionInfo(path).FileDescription);}
        catch(Exception e)when(e is IOException or UnauthorizedAccessException or ArgumentException){}
        if(described.Count>200)described.Clear();
        return described[path]=name;
    }
    // A description can be a sentence or a file name. Only something that looks like a name is used.
    internal static string PlainDescription(string? text)
    {
        string name=Regex.Replace(text??"",@"\s+"," ").Trim();
        name=Regex.Replace(name,@"(?i)(?:[ ,]+(?:application|executable|\.exe))+$","");
        return name.Length is >=2 and <=40 && name.Split(' ').Length<=5 && Regex.IsMatch(name,@"\p{L}") && !Regex.IsMatch(name,@"(?i)\.(?:exe|dll|bin)\b|[\\/:<>|]|^(?:application|launcher|setup|electron)$")?name:"";
    }
    internal static string? ProgramLabel(uint pid)
    {
        if(pid==0)return null;
        string path=BrowserImage(pid);
        return Apps.NameOf(path) ?? (Description(path) is {Length:>0} own?Clean(AppNames.WithoutVersion(own),40):null);
    }
    // The spoken name against the installed app, and against the program's own description.
    static bool ProgramNamed(string app,uint pid)
    {
        if(Apps.MatchesProcess(app,(int)pid))return true;
        string path=BrowserImage(pid);
        return !IsShell(path) && (AppNames.SameProgram(app,Apps.NameOf(path)) || AppNames.SameProgram(app,Description(path)));
    }
    static bool IsShell(string path)=>Regex.IsMatch(path,@"(?i)\\(?:explorer|applicationframehost|msedgewebview2|javaw?|pythonw?|dotnet|electron)\.exe$");
}
