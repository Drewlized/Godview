using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.ExceptionServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

/// <summary>Where other parts of the app can follow the jobs in File Explorer and Excel.</summary>
internal static class DirectTurns
{
    internal static readonly JobLog Log=new();
    /// <summary>Set by the undo code. Called on the job's own thread, right after each file change.</summary>
    internal static Func<string,string?>? StampOf=null;
    /// <summary>After every job, also one that was stopped or partly failed. Raised on the window's thread.</summary>
    internal static event Action<JobReport>? Finished;
    internal static void Finish(JobReport report){Log.Add(report);Finished?.Invoke(report);}
    /// <summary>Puts the old cells back after "cells", "clear" or "sort". Null when it worked, otherwise a plain reason.</summary>
    internal static Task<string?> PutBack(JobChange change,CancellationToken token)=>Sta(()=>{
        token.ThrowIfCancellationRequested();
        try{return ExcelJobs.PutBack(new ExcelApp(),change);}catch(InvalidOperationException e){return e.Message.TrimEnd('.');}
    });
    // File Explorer and Excel both need a thread of this kind. A new one for each step keeps the window responsive.
    internal static Task<T> Sta<T>(Func<T> work)
    {
        var done=new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread=new Thread(()=>{try{done.SetResult(work());}catch(Exception e){done.SetException(e);}}){IsBackground=true,Name="Direct job"};
        if(OperatingSystem.IsWindows())thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return done.Task;
    }
}

public partial class Popup
{
    /// <summary>A question about files or cells. It waits in WindowsOpen like every other question.</summary>
    sealed record DirectAsk(DirectStep Step,DirectRequest Request,int At,ExplorerJobs? Files,ExcelJobs? Sheets,string Before);
    IExplorer explorer=new ExplorerShell();
    ISheets sheets=new ExcelApp();

    // Null means the words belong to another route.
    async Task<string?> DirectTurn(string q,string cmd,IntPtr target,WindowsOpen open,CancellationToken token)
    {
        if(open.Direct is {} ask){
            windowsPrivate=true;
            if(ask.Step.Choices is {} choices){
                if(WindowsControl.YesNo(cmd)==false)return ask.Before+"Okay. Nothing more was changed.";
                if(DirectStep.Pick(cmd,choices.Select(c=>c.Label).ToArray()) is int at)return await DirectRun(q,ask with{Before=""},()=>choices[at].Next(),token);
                if(WindowsControl.YesNo(cmd)==true || WindowsControl.Unclear(cmd))return DirectQuestion(ask with{Before=""});
            }
            else if(ask.Step.Named is {} named){
                if(WindowsControl.YesNo(cmd)==false)return "Okay. Nothing was changed.";
                // Another request is not a name.
                if(Undecided(cmd) is bool wait)return wait?DirectQuestion(ask with{Before=""}):"Okay. Nothing was changed.";
                if(DirectRequest.Read(cmd,DirectFront(target),DateTime.Now)==null && !Regex.IsMatch(cmd,@"^(?:open|close|play|stop|what|how|why|search|google|go to|turn)\b",RegexOptions.IgnoreCase) && cmd.Length<=80)
                    return await DirectRun(q,ask with{Before=""},()=>named(Regex.Replace(cmd,"^(?:call it|name it|it['’]s|just|the name is) ","",RegexOptions.IgnoreCase).Trim().Trim('"','“','”','.')),token);
            }
            else{
                if(WindowsControl.Unclear(cmd))return DirectQuestion(ask with{Before=""});
                if(WindowsControl.YesNo(cmd) is bool agreed){
                    if(!agreed)return "Okay. I left it alone.";
                    // The question is answered. What is left is the step itself.
                    var step=ask.Step;
                    return await DirectRun(q,ask with{Before=""},step.Yes??(()=>step with{Question=null}),token);
                }
            }
        }
        if(Intent.IsDiscussion(q))return null;
        if(DirectRequest.Read(cmd,DirectFront(target),DateTime.Now) is not {} request)return null;
        // "Sort by date?" asks about it. Counting and reading are questions anyway.
        if(WindowsControl.OnlyAsks(q) && (request.Files.Any(f=>f.Verb!=FileVerb.Count) || request.Sheets.Any(s=>s.Verb is not (SheetVerb.Read or SheetVerb.Formula or SheetVerb.Stat or SheetVerb.Size or SheetVerb.Sheets))))return null;
        windowsPrivate=true;
        nint front=target;
        ExplorerJobs? files=request.Files.Length>0?new(explorer,front):null;ExcelJobs? cells=request.Sheets.Length>0?new(sheets,front):null;
        return await DirectRun(q,new(DirectStep.Other,request,0,files,cells,""),null,token);
    }
    static FrontApp DirectFront(IntPtr target)=>Desktop.Browser(target)?FrontApp.Browser:Desktop.AppOf(target) switch{
        "explorer" when Desktop.FolderWindow(target)=>FrontApp.Explorer,"excel"=>FrontApp.Excel,_=>FrontApp.Other};
    /// <summary>
    /// What a click must confirm before this reply counts, when another app was playing sound. Null when the reply
    /// answers nothing. The click rule asks for it once that rule is part of the app.
    /// </summary>
    static (string What,string Button)? DirectClick(DirectAsk ask,string cmd)
    {
        if(ask.Step.Choices is {} choices)return DirectStep.Pick(cmd,choices.Select(c=>c.Label).ToArray()) is int at?("Use "+ExcelJobs.Quote(choices[at].Label)+"?","Continue"):null;
        if(ask.Step.Named!=null)return ("Is this the name? "+ExcelJobs.Quote(cmd),"Continue");
        return WindowsControl.YesNo(cmd)==true && !WindowsControl.Unclear(cmd)?(ask.Step.Question!,ask.Step.Button):null;
    }
    /// <summary>A reply that is no name: true for "hold on", false for "nothing", null for anything else.</summary>
    internal static bool? Undecided(string reply)
    {
        string q=WindowsSettings.Words(reply);
        if(Regex.IsMatch(q,"^(?:(?:oh|well|actually|no) )*(?:nothing|none|no name|never ?mind|forget (?:it|that|about it)|skip (?:it|that)|(?:i )?(?:do not|dont|don t) (?:want|need) (?:it|one|a folder|to)|no folder)(?: (?:then|thanks|thank you|please|anymore))*$"))return false;
        if(WindowsControl.Unclear(reply) || WindowsControl.YesNo(reply)==true)return true;
        return Regex.IsMatch(q,"^(?:(?:um+|uh+|er+m?|hm+|oh|well|okay|ok|so|yes|yeah) ?)*(?:$|(?:please )?(?:wait|hold on|hang on)(?: (?:a|one|for|let|i|please|up|there|now)\\b.*)?$|(?:just )?(?:give me )?(?:a|one) (?:sec|second|moment|minute)\\b|let me (?:think|see|check)\\b|(?:i )?(?:do not|dont|don t) know\\b|(?:i )?have no idea\\b|no idea$|dunno$|(?:im|i m|i am) not sure\\b|not sure(?: yet)?$|(?:i )?(?:havent|haven t|have not) decided\\b|i(?:m| m| am)? (?:thinking|still thinking)\\b|(?:you (?:choose|pick|decide)|whatever|anything|surprise me)(?: .*)?$)")?true:null;
    }
    string DirectQuestion(DirectAsk ask)
    {
        Ask(new(null,0,null,false,Direct:ask),60);
        return ask.Before+ask.Step.Question;
    }
    /// <summary>Looks first, asks when it has to, and carries on with the later steps only when a step is complete.</summary>
    async Task<string?> DirectRun(string q,DirectAsk job,Func<DirectStep>? next,CancellationToken token)
    {
        // Everything from here can come from a file or a cell, so it stays out of the next model request.
        windowsPrivate=true;
        string said=job.Before;
        for(int i=job.At;i<job.Request.Count;i++){
            State(2,"Looking");
            int at=i;
            var look=next??(()=>job.Files!=null?job.Files.Prepare(job.Request.Files[at]):job.Sheets!.Prepare(job.Request.Sheets[at]));
            next=null;
            var step=await Safely(look,token);
            if(step.NotMine)return said==""?null:said+"I couldn’t tell what the next part means, so I stopped there.";
            if(step.Reply is {} reply){
                said+=reply+" ";
                // A sheet that isn't there must not send the next value to the sheet in front.
                if(i+1<job.Request.Count && !step.Fine)return said+"I stopped there, because the next part depends on it.";
                continue;
            }
            if(step.Question!=null && (Navigate.IsChecked==true || step.Run==null))return DirectQuestion(job with{Step=step,At=i,Before=said});
            // With automatic actions off, the button is the approval.
            await AllowWindowsStep(q,step.Question??step.Summary,step.Button,token);
            var report=await DirectWork(step,token);
            said+=report.Text+" ";
            if(step.After?.Invoke(report) is {} more)return DirectQuestion(job with{Step=more,At=i,Before=said});
            if(i+1<job.Request.Count && !report.Complete)return said+"I stopped there, because the next part depends on it.";
        }
        return said.TrimEnd();
    }
    static async Task<DirectStep> Safely(Func<DirectStep> look,CancellationToken token)
    {
        try{return await DirectTurns.Sta(look).WaitAsync(TimeSpan.FromSeconds(15),token);}
        catch(TimeoutException){return DirectStep.Say("That took too long to look at, so I changed nothing.");}
        catch(Exception e)when(e is System.Runtime.InteropServices.COMException or InvalidCastException or Microsoft.CSharp.RuntimeBinder.RuntimeBinderException or System.IO.IOException or UnauthorizedAccessException){return DirectStep.Say("Windows didn’t let me look at that, so I changed nothing.");}
    }
    async Task<JobReport> DirectWork(DirectStep step,CancellationToken token)
    {
        State(2,"Working");
        // Runs before every item. A pause waits here, and Stop ends the job here.
        void Gate()
        {
            token.ThrowIfCancellationRequested();
            Dispatcher.InvokeAsync(()=>TaskCheckpoint(token)).Task.Unwrap().WaitAsync(token).GetAwaiter().GetResult();
            RequireReadyToDispatch();
        }
        // Not cut short from outside: the report has to say what was already done.
        var (report,stop)=await DirectTurns.Sta(()=>step.Run!(Gate));
        DirectTurns.Finish(report);
        if(stop==null)return report;
        // The task is over, and the person still needs to know how far it got.
        if(report.Done>0)_=Dispatcher.BeginInvoke(()=>{if(session==null)Caption(report.Text);});
        ExceptionDispatchInfo.Capture(stop).Throw();
        return report;
    }
}
