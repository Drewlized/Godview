using System;
using System.Text.RegularExpressions;

namespace DrewOrbit;

// What identifies one open window. A handle and a process ID can both be reused
// by Windows, so the process start time and class are part of the identity.
internal sealed record WindowCard(nint Handle,uint Pid,long Started,string Class,string Process,string Title,
    int Display,string Place,bool Minimized,bool Readable,bool Hidden=false,string Why="")
{
    internal string App=>AppName(Process,Title);
    internal bool Browser=>Process is "chrome" or "msedge" or "firefox" or "brave" or "vivaldi" or "opera";
    // The title is left out: it changes when the person opens another message.
    internal bool Same(WindowCard? other)=>other!=null && Handle==other.Handle && Pid==other.Pid &&
        Started!=0 && Started==other.Started && Class==other.Class && Process==other.Process;
    // The same window, still showing what it showed.
    internal bool Unchanged(WindowCard? other)=>Same(other) && Steady(Title)==Steady(other!.Title);
    // A new message changes "Inbox (3)" to "Inbox (4)". A number anywhere else can
    // be part of a file's name, so it still counts.
    static string Steady(string title){
        title=Regex.Replace(title,@"^(?:[●•*] ?|\(\d{1,4}\+?\) ?)+","");
        return Regex.IsMatch(title,@"\b(?:gmail|outlook|mail)\b",RegexOptions.IgnoreCase)?Regex.Replace(title,@"^([\p{L} ]{2,20}) \(\d{1,5}\)(?= [-–—] )","$1"):title;
    }
    // Titles come from other programs. Keep them short, on one line and in quotes.
    internal string Label{get{
        var title=SecretWords.Title(Regex.Replace(Title,@"[\p{C}\s“”]+"," ").Trim());
        if(title.Length>60)title=title[..60].TrimEnd()+"…";
        return App+", “"+title+"”"+(Minimized?", minimized":Place.Length>0?", "+Place:"");
    }}
    // Never put a title in a log by accident.
    public override string ToString()=>"window "+Process;

    internal static string AppName(string process,string title)=>process switch{
        "outlook" or "olk"=>"Outlook","winword"=>"Word","excel"=>"Excel","powerpnt"=>"PowerPoint","onenote" or "onenoteim"=>"OneNote",
        "chrome"=>"Chrome","msedge"=>"Edge","firefox"=>"Firefox","brave"=>"Brave","vivaldi"=>"Vivaldi","opera"=>"Opera",
        "notepad"=>"Notepad","notepad++"=>"Notepad++","acrord32" or "acrobat"=>"Acrobat","sumatrapdf"=>"Sumatra PDF",
        "ms-teams" or "teams"=>"Teams","slack"=>"Slack","discord"=>"Discord","explorer"=>"File Explorer",
        "thunderbird"=>"Thunderbird","code"=>"VS Code","soffice.bin" or "soffice"=>"LibreOffice","hxcalendarappimm"=>"Calendar",
        // Store apps share one host process. Their own name ends the title.
        "applicationframehost"=>title.Split(" - ")[^1].Trim() is {Length:>0 and <=30} name?name:"Windows app",
        ""=>"App",_=>char.ToUpperInvariant(process[0])+process[1..]
    };
}
