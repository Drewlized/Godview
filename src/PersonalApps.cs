using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

/// <summary>
/// Apps that install for one person, in AppData instead of Program Files: Spotify, Discord, Zoom, Telegram and many more.
/// Being in the Start menu with a fitting name is not enough. An installer must also have registered the app with Windows
/// from that same folder, so a loose file or a download never counts.
/// </summary>
internal static class PersonalApps
{
    const StringComparison Same=StringComparison.OrdinalIgnoreCase;
    const RegexOptions Loose=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
    // Windows paths, also when the rules are checked on another system.
    static string Last(string path)=>path[(path.LastIndexOf('\\')+1)..];
    static string Parent(string path)=>path.LastIndexOf('\\') is >0 and var at?path[..at]:"";
    static string Letters(string s)=>Regex.Replace(s.ToLowerInvariant(),@"[^\p{L}\p{N}]","");
    static readonly Regex risky=new(@"install|unins|setup|update|reset|powershell|terminal|cmd\.exe|bash|admin|helper|remove|repair|regedit|(?<!de)script|compiler|console|debug|system32|"+
        @"(?:^|\\)(?:temp|tmp|cache|downloads?|packages|windowsapps|startup|inetcache|user data)(?:\\|$)|\\(?:python|node|electron|javaw?|ruby|perl|php|curl|ssh|pwsh)\w*\.exe$|"+
        // Words typed into these would run as commands.
        @"\\(?:git(?:-\w+)?|deno|bun|hyper|wt|alacritty|wezterm(?:-gui)?|kitty|warp|tabby|conemu\w*|cmder|mintty|putty|nu|termius|windterm|mobaxterm|wave(?:term)?|ghostty|rio|contour)\.exe$",Loose);

    /// <summary>
    /// The program to start for a Start menu entry, or null. Homes: AppData\Local and AppData\Roaming.
    /// Registered: the folders and files that the installed programs gave to Windows.
    /// </summary>
    internal static string? Program(string title,string? target,string? arguments,string[] homes,IEnumerable<string> registered,Func<string,string?> newest)
    {
        if(string.IsNullOrEmpty(target) || !Regex.IsMatch(target,@"^[A-Za-z]:\\") || Regex.IsMatch(target,@"\\\.{1,2}(?:\\|$)|[/""<>|*?]|:.*:"))return null;
        string? home=homes.Where(h=>h.Length>3).Select(h=>h.TrimEnd('\\')).FirstOrDefault(h=>target.StartsWith(h+"\\",Same));
        if(home==null)return null;
        string inside=target[(home.Length+1)..],program=target;
        // Windows reads "Temp." and "DOWNLO~1" as other folders.
        if(Regex.IsMatch(inside,@"[. ]\\|~\d"))return null;
        // The common "Update.exe --processStart Discord.exe" starter. Its own words are never passed on.
        if(Last(target).Equals("Update.exe",Same)){
            var starts=Regex.Match((arguments??"").Trim(),@"^--processStart[ =]""?(?<exe>[\p{L}\p{N} ._-]{1,60}\.exe)""?$",Loose);
            if(!starts.Success || inside.Count(c=>c=='\\')!=1 || newest(Parent(target)+"\\"+starts.Groups["exe"].Value) is not {} found)return null;
            program=found;inside=program.StartsWith(home+"\\",Same)?program[(home.Length+1)..]:"";
        }
        else if(!string.IsNullOrWhiteSpace(arguments))return null;
        if(!program.EndsWith(".exe",Same) || !inside.Contains('\\') || risky.IsMatch(inside))return null;
        string name=Letters(title),file=Letters(Last(program)[..^4]);
        if(name.Length<2 || file.Length<2 || !name.Contains(file,StringComparison.Ordinal) && !file.Contains(name,StringComparison.Ordinal))return null;
        return registered.Any(r=>Folder(r,home) is {} folder && program.StartsWith(folder+"\\",Same) && program[(folder.Length+1)..].Count(c=>c=='\\')<=2)?program:null;
    }
    // "C:\...\Spotify\Spotify.exe" /uninstall, C:\...\Zoom\bin\Zoom.exe,0 or just the folder. It must be the app's own folder.
    static string? Folder(string value,string home)
    {
        value=value.Trim();
        var quoted=Regex.Match(value,@"^""(?<path>[^""]+)""");
        string path=quoted.Success?quoted.Groups["path"].Value:value;
        var file=Regex.Match(path,@"^(?<path>.+?\.(?:exe|ico|dll))(?:[ ,].*)?$",Loose);
        if(file.Success)path=Parent(file.Groups["path"].Value);
        path=path.TrimEnd('\\');
        if(!path.StartsWith(home+"\\",Same) || Regex.IsMatch(path,@"\\\.{1,2}(?:\\|$)"))return null;
        string rest=path[(home.Length+1)..];
        return Regex.IsMatch(rest,@"^(?:Programs|Microsoft|Google|Temp|Packages)$",Loose)?null:path;
    }

    /// <summary>The entry without the person's own folder, because a user can be called Admin, and without the common starter.</summary>
    internal static string Plain(string id,string[] homes)=>
        homes.FirstOrDefault(h=>h.Length>3 && id.StartsWith(h.TrimEnd('\\')+"\\",Same)) is {} home?Regex.Replace(id[home.TrimEnd('\\').Length..],@"\\Update\.exe$","",Loose):id;

    // Such apps move to a new app-1.0.x folder with each update.
    static readonly Regex versioned=new(@"^(?<root>.+)\\app-\d+(?:\.\d+)*\\(?<exe>[^\\]+\.exe)$",Loose);
    internal static bool SameApp(string expected,string? seen)=>!string.IsNullOrEmpty(seen) &&
        versioned.Match(expected) is {Success:true} a && versioned.Match(seen) is {Success:true} b &&
        a.Groups["root"].Value.Equals(b.Groups["root"].Value,Same) && a.Groups["exe"].Value.Equals(b.Groups["exe"].Value,Same);
    /// <summary>The same program in the newest version folder. Anything else is returned unchanged.</summary>
    internal static string Current(string target)=>versioned.Match(target) is {Success:true} m?Newest(m.Groups["root"].Value+"\\"+m.Groups["exe"].Value)??target:target;
    internal static string? Newest(string plain)
    {
        try{
            return Directory.EnumerateDirectories(Parent(plain),"app-*").Select(d=>(Path:d+"\\"+Last(plain),Version:Version.TryParse(Last(d)[4..],out var v)?v:null))
                .Where(x=>x.Version!=null && File.Exists(x.Path)).OrderByDescending(x=>x.Version).Select(x=>x.Path).FirstOrDefault();
        }catch(Exception e)when(e is IOException or UnauthorizedAccessException or ArgumentException){return null;}
    }

    /// <summary>Where the installed programs of this person say they are. Read only.</summary>
    internal static string[] Registered()
    {
        var found=new List<string>();
        try{
            using var list=Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall");
            foreach(string name in list?.GetSubKeyNames()??[]){
                try{
                    using var app=list!.OpenSubKey(name);
                    foreach(string value in new[]{"InstallLocation","DisplayIcon","UninstallString"})
                        if(app?.GetValue(value) is string {Length:>3 and <600} text)found.Add(text);
                }catch(Exception e)when(e is IOException or UnauthorizedAccessException or System.Security.SecurityException){}
            }
        }catch(Exception e)when(e is IOException or UnauthorizedAccessException or System.Security.SecurityException){}
        return found.ToArray();
    }
}
