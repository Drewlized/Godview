using System;
using System.Runtime.CompilerServices;

namespace DrewOrbit;

/// <summary>Lets "undo the job" put back what the File Explorer and Excel jobs changed.</summary>
internal static class UndoDirect
{
    // The stamp is taken right after each change, so an edit made during the job is seen.
    // Finished is raised inside the request, so the steps join that request's job.
    [ModuleInitializer]
    internal static void Connect(){DirectTurns.StampOf=UndoLog.Stamp;DirectTurns.Finished+=Keep;}
    internal static void Keep(JobReport report){
        foreach(var change in report.Changes)UndoLog.Add(Step(change));
        if(report.Lasts && report.Changes.Length>0 && UndoLog.Current is {} job){job.Lasts=true;UndoLog.Keep();}
    }
    static UndoStep Step(JobChange c){
        string from=Name(c.From),to=Name(c.To);
        switch(c.Kind){
            case "move":return new("move","moved "+to,c.From,c.To,After:c.Stamp);
            case "rename":return new("move",$"renamed {from} to {to}",c.From,c.To,After:c.Stamp);
            // The original is in the Recycle Bin. Taking this copy away as well would leave neither.
            case "move-drive":return new("none",$"moved {to} to another drive",Why:"the original is in the Recycle Bin, so I left the copy alone");
            case "copy":return new("copy","copied "+from,c.From,c.To,After:c.Stamp);
            case "made":return new("copy","saved "+to,c.From,c.To,After:c.Stamp);
            case "create-folder":return new("folder","made the folder "+to,To:c.To,After:c.Stamp);
            case "recycle":return new("none",$"deleted {from}",Why:"it is in the Recycle Bin");
            case "cells" or "clear" or "sort":
                string did=c.Kind switch{"clear"=>"cleared","sort"=>"sorted",_=>"changed"};
                string stays=c.Kind=="sort"?" (not the cell colors)":"";
                if(c.From.StartsWith("https://docs.google.com/spreadsheets/",StringComparison.Ordinal))return new("cells",$"{did} {c.To[(c.To.LastIndexOf('!')+1)..]} in your Google sheet",c.From,c.To){Back=token=>DirectTurns.PutBack(c,token)};
                return new("cells",$"{did} {c.To} in {from}{stays}",c.From,c.To){Back=token=>DirectTurns.PutBack(c,token)};
            // Excel empties its own undo list after a change like these, so its Undo is no way out.
            case "table":return new("none",$"made {to} a table in {from}",Why:"the cells themselves are as they were");
            case "table-row":return new("none","added a row to a table in "+from,Why:"delete the row in the sheet");
            case "table-column":return new("none","added a column to a table in "+from,Why:"delete the column in the sheet");
            case "filter":return new("none","changed a filter in "+from,Why:"say “clear the filter” to see every row");
            case "office" when c.Undo is {} undo:
                return undo.Back is {} back?new("document",undo.Did,c.From,c.To){Back=token=>DirectTurns.Office(back,token)}:new("none",undo.Did,Why:undo.Why);
            case "workbook":return new("none","made a workbook",Why:"delete it yourself if you don’t want it");
            default:return new("none","one other change");
        }
    }
    static string Name(string path)=>path.TrimEnd('\\','/').Split('\\','/')[^1];
}
