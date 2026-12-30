using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

/// <summary>Up to four steps from one sentence. Files and Sheets are never mixed.</summary>
internal sealed record DirectRequest(FileJob[] Files,SheetJob[] Sheets)
{
    internal int Count=>Files.Length+Sheets.Length;
    internal static DirectRequest? Read(string cmd,FrontApp front,DateTime now)
    {
        // "Sort by date and then select the first three". Every part has to be clear, or none is taken.
        foreach(var parts in Splits(cmd)){
            if(parts.Select(p=>ExplorerRequest.Read(p,front,now)).ToArray() is {} files && files.All(f=>f!=null))return new(files!,[]);
            if(parts.Select(p=>ExcelRequest.Read(p,front)).ToArray() is {} sheets && sheets.All(s=>s!=null))return new([],sheets!);
        }
        return null;
    }
    static readonly Regex Joint=new(@"(?:,? and then|,? then|,? and|,) (?=(?:move|copy|put|drag|delete|recycle|sort|order|select|deselect|rename|show|make|create|add|fill|set|write|enter|clear|filter|save|go to|turn|convert|call|name)\b)",RegexOptions.IgnoreCase);
    static IEnumerable<string[]> Splits(string cmd)
    {
        var parts=Joint.Split(cmd).Select(p=>p.Trim()).ToArray();
        // A name such as "Copy and Move" could look like two requests, so quotes keep a sentence whole.
        if(parts.Length is >1 and <=4 && cmd.IndexOfAny(['"','“','”'])<0)yield return parts;
        yield return [cmd];
    }
}
