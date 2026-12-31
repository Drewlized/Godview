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
    internal static Func<string,string,ISheets> Excel=DrewOrbit.Office.SheetsWith;
    /// <summary>Puts the old cells back after "cells", "clear" or "sort". Null when it worked, otherwise a plain reason.</summary>
    internal static Task<string?> PutBack(JobChange change,CancellationToken token)=>Sta(()=>{
        token.ThrowIfCancellationRequested();
        try{return ExcelJobs.PutBack(Excel(change.From,change.To.LastIndexOf('!') is >0 and var at?change.To[..at]:""),change);}catch(InvalidOperationException e){return e.Message.TrimEnd('.');}
    },token);
    internal static Task<string?> Office(Func<string?> back,CancellationToken token)=>Sta(()=>{
        token.ThrowIfCancellationRequested();
        try{return back();}catch(InvalidOperationException e){return e.Message.TrimEnd('.');}
    });
    /// <summary>For work that presses keys: "stop", as the thread that does the job sees it.</summary>
    [ThreadStatic] internal static CancellationToken Stopped;
    // File Explorer and Excel both need a thread of this kind. A new one for each step keeps the window responsive.
    internal static Task<T> Sta<T>(Func<T> work,CancellationToken stop=default)
    {
        var done=new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread=new Thread(()=>{Stopped=stop;try{done.SetResult(work());}catch(Exception e){done.SetException(e);}}){IsBackground=true,Name="Direct job"};
        if(OperatingSystem.IsWindows())thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return done.Task;
    }
}

public partial class Popup
{
    /// <summary>A question about files or cells. It waits in WindowsOpen like every other question.</summary>
    sealed record DirectAsk(DirectStep Step,DirectRequest Request,int At,ExplorerJobs? Files,ExcelJobs? Sheets,IOfficeJobs? Office,string Before,UndoJob? Undo=null)
    {
        internal bool YesNo=>Step.Choices==null && Step.Named==null;
        internal string Leave=>At>0?"Okay. Nothing more was changed.":"Okay. Nothing was changed.";
        internal string Button=>Step.Button;
        internal bool Sends=>Step.Sends;
        /// <summary>The words of the step that the question is about.</summary>
        internal string Asked=>At<Request.Parts.Length?Request.Parts[At]:"";
    }
    IExplorer explorer=new ExplorerShell();
    Func<nint,ISheets> sheetsFor=DrewOrbit.Office.Sheets;
    Func<FrontApp,nint,IOfficeJobs> office=Office.Jobs;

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
                if(WindowsControl.YesNo(cmd)==false)return ask.Leave;
                if(!SaidAsName(cmd) && Undecided(cmd) is bool wait)return wait?DirectQuestion(ask with{Before=""}):ask.Leave;
                if(IsName(ask,cmd))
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
                // "Yes, make it tomorrow" or "yes, but only one": more than a yes and no request of its own.
                if(DirectYes.AndMore(cmd) && DirectAsked(cmd,target)==null)return DirectQuestion(ask with{Before=""});
            }
        }
        if(DirectAsked(cmd,target) is not {} request)return null;
        // "Add a point saying don't wait" is a request, whatever the point says.
        if(Intent.IsDiscussion(q) && !request.Office.Any(o=>o.EndsInText))return null;
        // The person's own text keeps its last word and mark. "Thanks" and "?" are cut from every other request.
        if(request.Office.Any(o=>o.EndsInText) && q.IndexOf(cmd,StringComparison.Ordinal) is >=0 and var from && DirectAsked(q[from..].Trim(),target) is {} whole)request=whole;
        // "Sort by date?" asks about it. Counting and reading are questions anyway.
        if(WindowsControl.OnlyAsks(q) && (request.Files.Any(f=>f.Verb!=FileVerb.Count) || request.Sheets.Any(s=>s.Verb is not (SheetVerb.Read or SheetVerb.Formula or SheetVerb.Stat or SheetVerb.Size or SheetVerb.Sheets)) || request.Office.Any(o=>!o.OnlyReads && !o.EndsInText)))return null;
        windowsPrivate=true;
        nint front=target;
        ExplorerJobs? files=request.Files.Length>0?new(explorer,front):null;ExcelJobs? cells=request.Sheets.Length>0?new(sheetsFor(front),front):null;
        IOfficeJobs? program=request.Office.Length==0?null:request.Office[0] is AcrossJob?new AcrossJobs(explorer,sheetsFor(front),office,DirectFront(target),front):office(request.Office[0].App,front);
        var job=new DirectAsk(DirectStep.Other,request,0,files,cells,program,"");
        if(request.Doubt is {} name)return DirectQuestion(job with{Step=new(){Question=$"Is {ExcelJobs.Quote(name)} the whole name? I would do it now, not later.",
            Yes=()=>files!=null?files.Prepare(request.Files[0]):cells!=null?cells.Prepare(request.Sheets[0]):program!.Prepare(request.Office[0])}});
        return await DirectRun(q,job,null,token);
    }
    /// <summary>The request ends in the person's own text, such as a message.</summary>
    static bool EndsInText(string cmd,IntPtr target)=>DirectAsked(cmd,target)?.Office.Any(o=>o.EndsInText)==true;
    /// <summary>One request through several programs. It stays whole, because its later parts mean what the earlier ones made.</summary>
    static bool AcrossTakes(string q,IntPtr target)=>DirectAsked(Actions.CommandText(q),target)?.Office is [AcrossJob,..];
    static DirectRequest? DirectAsked(string cmd,IntPtr target)
    {
        var front=DirectFront(target);var asked=DirectRequest.Read(cmd,front,DateTime.Now);
        return asked?.Office is [AcrossJob,..] && MicrosoftMeant(cmd,target,asked)?DirectRequest.Read(cmd,front,DateTime.Now,false):asked;
    }
    /// <summary>With only LibreOffice switched on, a sentence that would end in an open Microsoft program is left to the other routes.</summary>
    static bool MicrosoftMeant(string cmd,IntPtr target,DirectRequest asked)
    {
        if(DrewOrbit.Office.Microsoft)return false;
        // Without LibreOffice nothing here can do it.
        if(!LibreOffice.Installed)return true;
        bool Open(string app,string name)=>Desktop.AppOf(target)==app || Regex.IsMatch(Regex.Replace(cmd,"[\"“][^\"”]*[\"”]",""),@"\b(?:"+name+@")\b",RegexOptions.IgnoreCase) && Desktop.WindowsOf(app).Length>0;
        // "This sheet" is the one in Excel when Excel is open and Calc isn't in front.
        bool sheet=asked.Office.OfType<AcrossJob>().Any(a=>a.Kind is AcrossKind.Bring or AcrossKind.Rename || a.Sheet!=null) && DirectFront(target)!=FrontApp.Excel && Desktop.WindowsOf("excel").Length>0;
        return sheet || Open("winword","word") || Open("powerpnt","power ?point") || Open("excel","excel");
    }
    /// <summary>Word or PowerPoint is in front and does this itself, so the text on the screen isn't read for it.</summary>
    static bool OfficeTakes(string q,IntPtr target)=>AcrossTakes(q,target) || DirectFront(target) is FrontApp.Word or FrontApp.PowerPoint && DirectAsked(Actions.CommandText(q),target) is {Office.Length:>0};
    static FrontApp DirectFront(IntPtr target)=>Desktop.Browser(target)?DrewOrbit.Office.Google && Desktop.SheetKey(target)!=""?FrontApp.Excel:FrontApp.Browser:Desktop.AppOf(target) switch{
        "explorer" when Desktop.FolderWindow(target)=>FrontApp.Explorer,"excel"=>FrontApp.Excel,"winword" when DrewOrbit.Office.Microsoft=>FrontApp.Word,"powerpnt" when DrewOrbit.Office.Microsoft=>FrontApp.PowerPoint,
        "soffice.bin" or "soffice" when DrewOrbit.Office.Libre=>Desktop.Name(target) is var title && LibreOffice.Writer(title)?FrontApp.Word:LibreOffice.Impress(title) || LibreOffice.Presenting(title)?FrontApp.PowerPoint:LibreOffice.Calc(title)?FrontApp.Excel:FrontApp.Other,_=>FrontApp.Other};
    /// <summary>
    /// What a click must confirm before this reply counts, when another app was playing sound. Null when the reply
    /// answers nothing. The click rule asks for it once that rule is part of the app.
    /// </summary>
    static (string What,string Button)? DirectClick(DirectAsk ask,string cmd)
    {
        if(ask.Step.Choices is {} choices)return DirectStep.Pick(cmd,choices.Select(c=>c.Label).ToArray()) is int at?("Use "+ExcelJobs.Quote(choices[at].Label)+"?","Continue"):null;
        // "No" and another request are no name, so there is nothing to confirm.
        if(ask.Step.Named!=null)return !IsName(ask,cmd)?null:("Is this "+(ask.Office!=null?"right":"the name")+"? "+ExcelJobs.Quote(cmd),"Continue");
        return WindowsControl.YesNo(cmd)==true && !WindowsControl.Unclear(cmd)?(ask.Step.Question!,ask.Step.Button):null;
    }
    // "Call it" and quotes leave no doubt. Without them, another request is not a name.
    static bool SaidAsName(string cmd)=>Regex.IsMatch(cmd,"^(?:call it|name it|the name is) .|^[\"“].+[\"”]$",RegexOptions.IgnoreCase);
    static bool IsName(DirectAsk ask,string cmd)=>cmd.Length<=(ask.Office!=null?500:80) && WindowsControl.YesNo(cmd)==null &&
        (SaidAsName(cmd) || Undecided(cmd)==null && DirectRequest.Read(cmd,ask.Files!=null?FrontApp.Explorer:ask.Office!=null?ask.Request.Office[0].App:FrontApp.Excel,DateTime.Now)==null &&
        // "Open a shop, hire two people and sell" is a list of points.
        (ask.Office!=null && cmd.Contains(',') || !Command.IsMatch(WindowsSettings.Words(cmd))));
    // The second group needs an object after it, because "Show photos" and "Set lists" are good names.
    static readonly Regex Command=new(@"^(?:(?:please|now|just|and|then|okay|ok|hey|godview) )*(?:(?:open|close|quit|play|pause|resume|stop|cancel|what|whats|how|why|who|where|search|google|go|turn|scroll|press|hit|type|click|tap|minimi[sz]e|maximi[sz]e|mute|unmute|paste|undo|redo|delete|remove|rename|deselect|refresh|reload|zoom|dim|launch|remind|can you|could you|would you|will you|i want you)\b|(?:volume|brightness) (?:up|down|to)\b|(?:next|previous|new|last|close) (?:tab|page|song|track|window|video)$|(?:show|set|run|check|read|start|write|send|find|save|take|move|make|create|switch|put|copy|cut|select|sort|tell|give|drag|add|restore|lock|skip|restart|shut|share|print) (?:me|it|this|that|these|those|them|the|my|a|an|all|up|down|to|by|everything|back|over|out|off)\b)");
    /// <summary>A reply that is no name: true for "hold on", false for "nothing", null for anything else.</summary>
    internal static bool? Undecided(string reply)
    {
        string q=WindowsSettings.Words(reply);
        const string start="^(?:(?:um+|uh+|er+m?|hm+|oh|well|okay|ok|so|yes|yeah) ?)*";
        if(WindowsControl.Unclear(reply) || WindowsControl.YesNo(reply)==true ||
            Regex.IsMatch(q,start+"(?:$|(?:please )?(?:wait|hold on|hang on)(?: (?:a|one|for|let|i|please|up|there|now)\\b.*)?$|(?:just )?(?:give me )?(?:a|one) (?:sec|second|moment|minute)\\b|let me (?:think|see|check)\\b|(?:i )?(?:do not|dont|don t) know\\b|(?:i )?have no idea\\b|no idea$|dunno$|(?:im|i m|i am) not sure\\b|not sure(?: yet)?$|(?:i )?(?:havent|haven t|have not) decided\\b|i(?:m| m| am)? (?:thinking|still thinking)\\b|(?:you (?:choose|pick|decide)|whatever|anything|surprise me)(?: .*)?$)"))return true;
        // Better no folder than one called "Don't".
        return Regex.IsMatch(q,start+"(?:(?:actually|sorry) )*(?:(?:no|nope|nah|not|dont|do not|never|undo|scratch|cancel|stop)\\b|(?:nothing|none|skip|leave|forget)(?: (?:it|that|this|about it|out|it out|for now|then|thanks|thank you|please|anymore))*$|i(?: have|ve)? changed my mind\\b|i (?:do not|dont|don t|didnt|did not)\\b)")?false:null;
    }
    string DirectQuestion(DirectAsk ask)
    {
        Ask(new(null,0,null,false,Direct:ask with{Undo=ask.Undo??UndoLog.Current}),60);
        return ask.Before+ask.Step.Question;
    }
    /// <summary>Looks first, asks when it has to, and carries on with the later steps only when a step is complete.</summary>
    async Task<string?> DirectRun(string q,DirectAsk job,Func<DirectStep>? next,CancellationToken token)
    {
        // Everything from here can come from a file or a cell, so it stays out of the next model request.
        windowsPrivate=true;
        // An answer goes on with the job that asked, so "undo that" takes back what came before the question too.
        UndoLog.Resume(job.Undo);
        string said=job.Before;
        for(int i=job.At;i<job.Request.Count;i++){
            State(2,"Looking");
            int at=i;
            var look=next??(()=>job.Files!=null?job.Files.Prepare(job.Request.Files[at]):job.Sheets!=null?job.Sheets.Prepare(job.Request.Sheets[at]):job.Office!.Prepare(job.Request.Office[at]));
            next=null;
            var step=await Safely(look,token);
            if(step.Inside!=null)step=await LookInside(step,token);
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
        // What takes too long also has to end, or its keys go on after the answer.
        using var late=CancellationTokenSource.CreateLinkedTokenSource(token);
        try{return await DirectTurns.Sta(look,late.Token).WaitAsync(TimeSpan.FromSeconds(15),token);}
        catch(TimeoutException){late.Cancel();return DirectStep.Say("That took too long to look at, so I changed nothing.");}
        catch(Exception e)when(e is System.Runtime.InteropServices.COMException or InvalidCastException or Microsoft.CSharp.RuntimeBinder.RuntimeBinderException or System.IO.IOException or UnauthorizedAccessException){return DirectStep.Say("Windows didn’t let me look at that, so I changed nothing.");}
        // These are the jobs' own plain words. As an answer, they come after what was already done.
        catch(InvalidOperationException e)when(e is not ObjectDisposedException){string why=e.Message.TrimEnd('.');return DirectStep.Say(char.ToUpper(why[0])+why[1..]+".");}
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
        var (report,stop)=await DirectTurns.Sta(()=>step.Run!(Gate),token);
        DirectTurns.Finish(report);
        if(stop==null)return report;
        // The task is over, and the person still needs to know how far it got.
        if(report.Done>0)_=Dispatcher.BeginInvoke(()=>{if(session==null)Caption(report.Text);});
        ExceptionDispatchInfo.Capture(stop).Throw();
        return report;
    }
}
