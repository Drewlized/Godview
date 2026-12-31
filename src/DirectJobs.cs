using System;
using System.Collections.Generic;
using System.Linq;

namespace DrewOrbit;

// Saved or shown elsewhere, so only append.
internal enum JobState{Done,Failed,Skipped}
/// <summary>One file, folder or cell range. Name is what the person knows it by. Why is empty when it is done.</summary>
internal sealed record JobPart(string Name,JobState State,string Why="");
/// <summary>
/// How a change goes back. Did is what the undo list says, such as "replaced 3 words in Letter.docx". Back runs on a
/// thread for Office and gives null when it worked, otherwise a plain reason. Without Back, Why says what the person can do.
/// Back must look first, and leave everything alone when the person changed it since.
/// </summary>
internal sealed record OfficeUndo(string Did,Func<string?>? Back=null,string Why="");
/// <summary>
/// One thing that is different now. Kinds: move, move-drive, copy, rename, create-folder, recycle, cells, clear, sort, table,
/// table-row, table-column, filter, workbook. "move-drive" is a folder that was copied to another drive while the original
/// went to the Recycle Bin, so putting the copy away would leave the person with neither. For files, From and To are full paths, and To is empty when Windows did not
/// say where in the Recycle Bin a file went. For Excel, From is the workbook and To is "Sheet!B2:B9";
/// Before and After hold the cell formulas, row by row, so the old cells can be written back. After is null when Excel
/// made the change and then didn't let it be read. Stamp is what the
/// undo code noted about a file right after the change, so it can tell whether someone changed it later.
/// "made" is a new file, To, that was made from the document From.
/// "office" is a change in Word or PowerPoint, and Undo says how it goes back.
/// </summary>
internal sealed record JobChange(string Kind,string From,string To,string[][]? Before=null,string[][]? After=null,string? Stamp=null){internal OfficeUndo? Undo{get;init;}internal SheetLook[] Looks{get;init;}=[];}
/// <summary>Cells, such as "B2:B9", whose numbers look the same. Form is the program's own number for it.</summary>
internal readonly record struct SheetLook(string At,int Form);
/// <summary>What was asked, and what became of every part of it. Stopped means the person ended it early.</summary>
internal sealed record JobReport(string Asked,JobPart[] Items,JobChange[] Changes,bool Stopped=false,string Text="")
{
    /// <summary>It can still be undone after GODVIEW was closed and opened again.</summary>
    internal bool Lasts{get;init;}
    internal int Done=>Count(JobState.Done);
    internal int Failed=>Count(JobState.Failed);
    internal int Skipped=>Count(JobState.Skipped);
    int Count(JobState state)=>Items.Count(i=>i.State==state);
    internal bool Complete=>!Stopped && Failed==0 && Skipped==0;
}

/// <summary>
/// The latest jobs, for the final report and for a later undo of a whole job. It stays in memory:
/// file names and cell contents are not written to disk.
/// </summary>
internal sealed class JobLog
{
    internal const int Capacity=20;
    readonly object gate=new();
    readonly List<JobReport> jobs=[];
    internal void Add(JobReport job){lock(gate){jobs.Add(job);if(jobs.Count>Capacity)jobs.RemoveAt(0);}}
    internal JobReport? Last{get{lock(gate)return jobs.LastOrDefault();}}
    internal JobReport[] All{get{lock(gate)return jobs.ToArray();}}
}

/// <summary>Collects results while a job runs. Every item passes the gate first, so Stop works between items.</summary>
internal sealed class JobRun(string asked,Action gate)
{
    readonly List<JobPart> items=[];
    readonly List<JobChange> changes=[];
    internal bool Stopped{get;private set;}
    /// <summary>Why the gate closed. The caller throws it again after it has the report.</summary>
    internal Exception? Reason{get;private set;}
    internal bool Next(string name)
    {
        if(!Stopped)try{gate();return true;}catch(Exception e){Stopped=true;Reason=e;}
        items.Add(new(name,JobState.Skipped,"stopped before this one"));
        return false;
    }
    /// <summary>The gate closed in the middle of one item, and that item was taken back.</summary>
    internal void Halt(string name,string why,Exception reason){Stopped=true;Reason??=reason;items.Add(new(name,JobState.Skipped,why));}
    internal void Done(string name,JobChange? change=null)
    {
        items.Add(new(name,JobState.Done));
        if(change==null)return;
        // At once and not at the end of the job, or a person's edit in between would look like ours.
        if(change.Kind is "move" or "rename" or "copy" or "create-folder" or "made")
            try{change=change with{Stamp=DirectTurns.StampOf?.Invoke(change.To)};}catch(Exception e)when(e is System.IO.IOException or UnauthorizedAccessException){}
        changes.Add(change);
    }
    internal void Failed(string name,string why,JobChange? change=null){items.Add(new(name,JobState.Failed,why));if(change!=null)changes.Add(change);}
    internal void Skipped(string name,string why)=>items.Add(new(name,JobState.Skipped,why));
    internal JobReport Report(Func<JobReport,string> text)
    {
        var report=new JobReport(asked,items.ToArray(),changes.ToArray(),Stopped);
        return report with{Text=text(report)};
    }
}

/// <summary>
/// What a receipt or an invoice says. Date is year-month-day, or as it is written when day and month could be swapped.
/// Amount is null when the total isn't clear. Why says so in plain words, and is also set when nothing could be read.
/// </summary>
internal sealed record PaperFacts(string Date,string From,decimal? Amount,string Currency,string Why="",bool Refund=false,bool Bill=true);
/// <summary>A file and what it gets: a name or a folder, or the reason why it stays as it is.</summary>
internal sealed record InsideFound(string Path,string Name,string Why="")
{
    /// <summary>What the file was like just before it was read.</summary>
    internal (DateTime,DateTime,long)? Stamp{get;init;}
    internal PaperFacts? Paper{get;init;}
}
/// <summary>
/// What one request comes down to after looking at the real folder or workbook, before anything changes.
/// Exactly one of these is set: Reply (nothing to do), Choices (ask which), Question (ask yes or no) or only Run.
/// </summary>
internal sealed record DirectStep
{
    /// <summary>The words turned out to mean something else. Another route may know them.</summary>
    internal bool NotMine{get;init;}
    internal string? Reply{get;init;}
    /// <summary>The reply is what was asked for, or there was nothing left to do. Only then may a later part of the request go on.</summary>
    internal bool Fine{get;init;}
    internal string? Question{get;init;}
    internal (string Label,Func<DirectStep> Next)[]? Choices{get;init;}
    /// <summary>Takes a name as the answer, such as the name of a new folder.</summary>
    internal Func<string,DirectStep>? Named{get;init;}
    /// <summary>After yes, when there is more to look at first.</summary>
    internal Func<DirectStep>? Yes{get;init;}
    /// <summary>For the button when automatic actions are off.</summary>
    internal string Summary{get;init;}="";
    internal string Button{get;init;}="Continue";
    /// <summary>The question was about sending one message that is on the screen, so "send it" answers it.</summary>
    internal bool Sends{get;init;}
    internal Func<Action,(JobReport Report,Exception? Stop)>? Run{get;init;}
    /// <summary>A question that follows from the result, such as keeping both files.</summary>
    internal Func<JobReport,DirectStep?>? After{get;init;}

    /// <summary>These files have to be looked into first. Then goes on with what was found. Folders asks for a folder for each, not for a name.</summary>
    internal string[]? Inside{get;init;}
    internal bool Folders{get;init;}
    /// <summary>What a receipt or an invoice says is asked for. "which" leaves out everything that is neither.</summary>
    internal string Papers{get;init;}="";
    internal Func<InsideFound[],DirectStep>? Then{get;init;}

    internal static DirectStep Say(string text)=>new(){Reply=text};
    internal static DirectStep Answer(string text)=>new(){Reply=text,Fine=true};
    internal static readonly DirectStep Other=new(){NotMine=true};

    /// <summary>A number, an ordinal or words that fit exactly one label. Null when the reply is about something else.</summary>
    internal static int? Pick(string reply,string[] labels)
    {
        string q=System.Text.RegularExpressions.Regex.Replace(WindowsSettings.Words(reply),"^(?:(?:open|show me|read|the|use|its|i mean|number|option|in|on) )+|(?: (?:one|folder|window|workbook|document|presentation|please))+$","");
        int at=int.TryParse(q,out int n)?n-1:Array.IndexOf(["first","second","third","fourth","fifth","sixth"],q);
        if(at<0)at=Array.IndexOf(["one","two","three","four","five","six"],q);
        if(at>=0)return at<labels.Length?at:null;
        string[] words=FileRequest.Fold(q).Split(' ',StringSplitOptions.RemoveEmptyEntries);
        if(words.Length is 0 or >8)return null;
        var whole=Enumerable.Range(0,labels.Length).Where(i=>FileRequest.Fold(labels[i])==string.Join(' ',words)).ToArray();
        if(whole.Length==1)return whole[0];
        var fits=Enumerable.Range(0,labels.Length).Where(i=>words.All(w=>FileRequest.Has(labels[i],w))).ToArray();
        return fits.Length==1?fits[0]:null;
    }
}
