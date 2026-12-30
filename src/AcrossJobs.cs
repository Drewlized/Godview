using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace DrewOrbit;

/// <summary>
/// Carries one request through several programs. It has no way of its own into any of them: each step is planned and checked
/// by the jobs of the program it belongs to, so their questions, limits and undo stay the same. It only hands on what one step
/// made to the next one.
/// </summary>
internal sealed class AcrossJobs(IExplorer explorer,ISheets sheets,Func<FrontApp,nint,IOfficeJobs> office,FrontApp app,nint front):IOfficeJobs
{
    internal const int Rows=500,Cols=20,SlideRows=20,SlideCols=10;
    readonly ExplorerJobs files=new(explorer,front);readonly ExcelJobs cells=new(sheets,front);
    readonly Dictionary<FrontApp,IOfficeJobs> programs=[];
    /// <summary>The file that an earlier step wrote, and whether something new was started on the way.</summary>
    string made="";
    IOfficeJobs Program(FrontApp which)=>programs.TryGetValue(which,out var p)?p:programs[which]=office(which,front);

    public DirectStep Prepare(OfficeJob any)=>any is not AcrossJob job?DirectStep.Other:job.Kind switch{
        AcrossKind.Bring=>Bring(job),AcrossKind.Pdf=>Pdf(job),AcrossKind.Rename=>Rename(job),
        AcrossKind.OpenFolder or AcrossKind.OpenFile=>Open(job.Kind==AcrossKind.OpenFolder),
        _=>job.File!=null?files.Prepare(job.File):job.Sheet!=null?cells.Prepare(job.Sheet):Kept(Program(job.Office!.App).Prepare(job.Office))};

    DirectStep Bring(AcrossJob job)
    {
        bool word=job.To==FrontApp.Word;
        DirectStep Table(Cells from)=>cells.Give(from,word?Rows:SlideRows,word?Cols:SlideCols,word?"a document":"a slide",(table,title)=>Put(job,table,null,title));
        DirectStep Chart()=>cells.Chart(job.Called,(chart,title)=>Put(job,null,chart,title));
        return job.Chart?Chart():job.From is {} from?Table(from):cells.This(Chart,()=>Table(new("selection")));
    }
    DirectStep Put(AcrossJob job,Sheetful? table,Drawing? chart,string title)
    {
        string what=table?.What??chart!.What;bool word=job.To==FrontApp.Word;
        // Without the document in view, its end is where nobody has to look for it.
        OfficeJob Into(bool fresh)=>word?new WordJob(table!=null?WordVerb.Table:WordVerb.Picture){Cells=table,Image=chart,Rows=table?.Rows??0,Cols=table?.Cols??0,Place=job.Place??new(app==FrontApp.Word && !fresh?"cursor":"end")}:
            job.On!=null && !fresh?new SlideJob(SlideVerb.Place){At=job.On,Cells=table,Image=chart}:
            new SlideJob(SlideVerb.Add){Kind="titleonly",Text=job.Text!=""?job.Text:title,Cells=table,Image=chart,Place=job.Where,By=job.By};
        DirectStep Fresh()
        {
            OfficeJob start=word?new WordJob(WordVerb.New):new SlideJob(SlideVerb.New);
            string kind=word?"document":"presentation";
            return Chain(Program(job.To).Prepare(start),$"Put {what} in a new {kind}?",report=>{
                // The new window, or the old one would still be the one that is meant.
                nint window=report.Changes.LastOrDefault() is {} c?Program(job.To).WindowOf(c.From):0;
                if(window==0)return DirectStep.Say($"The new {kind} is open, but I couldn’t find it to put {what} in.");
                return (programs[job.To]=office(job.To,window)).Prepare(Into(true));
            });
        }
        var missing=Program(job.To).Missing();
        if(missing is {New:false} gone)return DirectStep.Say(gone.Why);
        if(job.New)return Fresh();
        if(missing!=null)return new(){Question=$"No {(word?"document":"presentation")} is open. Should I put {what} in a new one?",Yes=Fresh};
        return Program(job.To).Prepare(Into(false));
    }
    /// <summary>Two steps as one. The second is planned after the first, because it needs what that one made.</summary>
    static DirectStep Chain(DirectStep first,string summary,Func<JobReport,DirectStep> then)=>first.Run==null?first:new(){Summary=summary,Button="Continue",Run=gate=>{
        var (one,stop)=first.Run(gate);
        if(!one.Complete)return (one,stop);
        DirectStep next;
        try{next=then(one);}catch(InvalidOperationException e){next=DirectStep.Say(e.Message);}
        JobReport two=new("",[],[]);
        if(next.Run!=null && next.Question==null)(two,stop)=next.Run(gate);
        else two=new("",[new("the next part",JobState.Failed,next.Reply??next.Question??"It needs an answer first.")],[],Text:next.Reply??next.Question??"It needs an answer first.");
        return (one with{Items=[..one.Items,..two.Items],Changes=[..one.Changes,..two.Changes],Stopped=two.Stopped,Text=two.Complete?two.Text:one.Text+" "+two.Text},stop);
    }};

    /// <summary>Notes which file a step wrote, also when the step first has a question.</summary>
    DirectStep Kept(DirectStep step)=>step with{
        Choices=step.Choices?.Select(c=>(c.Label,(Func<DirectStep>)(()=>Kept(c.Next())))).ToArray(),
        Yes=step.Yes is {} yes?()=>Kept(yes()):null,
        Named=step.Named is {} named?said=>Kept(named(said)):null,
        Run=step.Run is {} run?gate=>{
            var done=run(gate);
            if(done.Report.Complete && done.Report.Changes.LastOrDefault(c=>c.To.EndsWith(".pdf",StringComparison.OrdinalIgnoreCase)) is {} file)made=file.To;
            return done;
        }:null};
    DirectStep Pdf(AcrossJob job)
    {
        string folder="";
        if(job.Folder!=""){
            folder=explorer.Place(job.Folder)??"";
            if(folder=="" || !Directory.Exists(folder))return DirectStep.Say($"I couldn’t find your {job.Folder} folder.");
        }
        if(job.To==FrontApp.Excel)return Kept(cells.Pdf(folder,job.Text));
        return Kept(Program(job.To).Prepare(job.To==FrontApp.Word?new WordJob(WordVerb.Pdf){Folder=folder,Text=job.Text}:new SlideJob(SlideVerb.Pdf){Folder=folder,Text=job.Text}));
    }
    DirectStep Open(bool folder)
    {
        if(made=="")return DirectStep.Say("I don’t know which file you mean.");
        string path=folder?Path.GetDirectoryName(made)??"":made,name=ExplorerJobs.Show(path);
        return new(){Summary=$"Open {name}?",Button="Open",Run=gate=>{
            var run=new JobRun("open "+name,gate);
            if(run.Next(name)){
                string? why;
                try{why=folder?explorer.OpenFolder(path):explorer.OpenFile(path);}catch(Exception e)when(e is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception or InvalidOperationException){why="Windows didn’t open it.";}
                if(why==null)run.Done(name);else run.Failed(name,why);
            }
            return (run.Report(r=>r.Stopped?"Stopped before opening it.":r.Failed>0?r.Items[0].Why:$"Opened {name}."),run.Reason);
        }};
    }
    DirectStep Rename(AcrossJob job)=>files.Listed(job.Files!,paths=>cells.Names(job.From,paths,files.RenameAll));
}
