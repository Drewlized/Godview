using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

/// <summary>"Undo that" for a whole job. Null means "not mine, carry on".</summary>
public partial class Popup
{
    // The yes is for these steps only. Work that is still ending can add more.
    (UndoJob Job,UndoStep[] Steps)? undoAsked;
    // The job that the last reply told the person about. "Undo the job" needs no second question then.
    (UndoJob Job,long At)? undoNamed;
    // Kept with the other open questions, so the click rule sees it and any other request, "stop" or a late reply drops it.
    static WindowsOpen undoQuestion=>nothingOpen with{Window=-1};
    async Task<string?> UndoTurn(string q,CancellationToken token)
    {
        string cmd=Actions.CommandText(q);var ask=UndoRequest.Read(cmd);
        bool bare=ask==UndoAsk.No && WindowsSettings.Words(cmd)=="undo";
        string? did=ask==UndoAsk.No?UndoRequest.Named(cmd):null;
        if(ask==UndoAsk.No && !bare && did==null)return null;
        var front=Desktop.Target(previous);bool folder=Desktop.FolderWindow(front);
        // "Undo" alone belongs to the app in front. There, my last job is the likelier meaning, and Excel's own list is empty after it.
        if(bare && UndoLog.LastChange() is {} && (folder || Desktop.AppOf(front)=="excel"))ask=UndoAsk.That;
        // Another app may have a move of its own. It is only about my job when there is one.
        if(did!=null && UndoLog.LastChange() is {} changed)ask=UndoRequest.Did(changed,did)?UndoAsk.Job:UndoAsk.That;
        if(ask==UndoAsk.No)return null;
        var (job,last)=UndoLog.Newest();
        bool named=undoNamed is {} told && ReferenceEquals(told.Job,job) && Environment.TickCount64-told.At<=60000;
        undoNamed=null;
        if(ask==UndoAsk.What && job!=null)undoNamed=(job,Environment.TickCount64);
        if(ask==UndoAsk.What)return job==null?"I have no changes to undo. I remember them for 12 hours while Godview is open, and files I named or sorted by what is in them for a week.":
            UndoRequest.Plan(job.Steps).Replace("I’ll undo","I can undo")+" Say “undo the job” to do it.";
        // Only the last job. When that one can't be undone, an older one isn't taken in its place.
        folder&=ask==UndoAsk.That;
        if(UndoLog.LastChange() is {} newest && !ReferenceEquals(newest,job) && (ask==UndoAsk.Job || folder || UndoLog.IsLatest(newest)))
            return "I can’t undo my last job. "+UndoRequest.Cannot(newest.Steps);
        bool page=recentPage is {} step && Environment.TickCount64-step.Time is >=0 and <=45000;
        var choice=UndoRequest.Choose(ask,job!=null,last,job==null?default:UndoLog.Clock()-job.At,page,named);
        // "Undo the rename" after a move: name what the last job was.
        if(did!=null && ask==UndoAsk.That && job!=null)choice=UndoChoice.Which;
        // Undo in File Explorer would take back something of the person's own, so with a folder in front it is never pressed unasked.
        if(choice==UndoChoice.NotMine && folder && !page && job!=null)choice=UndoChoice.Which;
        switch(choice){
            case UndoChoice.NotMine:return null;
            case UndoChoice.Nothing:
                return UndoLog.LastChange() is {} only?"I can’t undo my last job. "+UndoRequest.Cannot(only.Steps):"I have no changes to undo. I remember most of them only while Godview is open.";
            case UndoChoice.Which:
                undoNamed=(job!,Environment.TickCount64);
                return $"Do you mean my last job ({job!.Steps.Last(s=>s.CanGoBack).Say}), or the app in front? Say “undo the job” or “press undo”.";
        }
        var steps=job!.Steps;
        if(await UndoQuestion(steps,choice==UndoChoice.Ask,token) is string question){
            undoAsked=(job,steps);Ask(undoQuestion,45);
            return question;
        }
        await AllowWindowsStep(q,UndoRequest.Plan(steps),"Undo",token);
        return await RunUndo(job,steps,q,token);
    }
    static async Task<string?> UndoQuestion(UndoStep[] steps,bool always,CancellationToken token)
    {
        string? changed=await Task.Run(()=>UndoFiles.Changed(steps),token);
        const string end="Do you want that?";
        return UndoRequest.Question(steps,always || changed!=null) is not {} question?null:changed==null?question:question[..^end.Length]+changed+" "+end;
    }
    async Task<string?> UndoReply(string q,string cmd,WindowsOpen open,CancellationToken token)
    {
        if(open.Window!=undoQuestion.Window || undoAsked is not {} asked)return null;
        undoAsked=null;windowsPrivate=true; // File names stay out of the next model request.
        // "Okay" may only mean that the question was heard. Ask it again.
        if(WindowsControl.Unclear(cmd) && await UndoQuestion(asked.Steps,true,token) is string again){
            undoAsked=asked;Ask(undoQuestion,45);return again;
        }
        if(WindowsControl.YesNo(cmd) is not bool agreed)return null;
        if(!agreed)return "Okay. Nothing was changed.";
        await AllowWindowsStep(q,UndoRequest.Plan(asked.Steps),"Undo",token);
        return await RunUndo(asked.Job,asked.Steps,"Undo",token);
    }
    async Task<string> RunUndo(UndoJob job,UndoStep[] steps,string q,CancellationToken token)
    {
        UndoLog.Undoing(job);undoNamed=(job,Environment.TickCount64); // Stopped half way, it can go on.
        string cannot=UndoRequest.Cannot(steps);
        State(2,"Undoing");
        Thread(q,UndoRequest.Plan(steps));
        if(cannot!=""){
            if(Live)Caption(cannot);
            await Task.Delay(1200,token); // Time to read it and say stop.
        }
        var result=await UndoRequest.Run(job,steps,async()=>{await TaskCheckpoint(token);RequireReadyToDispatch();},token);
        return UndoRequest.Report(result,cannot);
    }
}
