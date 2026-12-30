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
        var ask=UndoRequest.Read(Actions.CommandText(q));
        if(ask==UndoAsk.No)return null;
        var (job,last)=UndoLog.Newest();
        bool named=undoNamed is {} told && ReferenceEquals(told.Job,job) && Environment.TickCount64-told.At<=60000;
        undoNamed=null;
        if(ask==UndoAsk.What && job!=null)undoNamed=(job,Environment.TickCount64);
        if(ask==UndoAsk.What)return job==null?"I have no changes to undo. I remember them for 12 hours, only while Godview is open.":
            UndoRequest.Plan(job.Steps).Replace("I’ll undo","I can undo")+" Say “undo the job” to do it.";
        bool page=recentPage is {} step && Environment.TickCount64-step.Time is >=0 and <=45000;
        var choice=UndoRequest.Choose(ask,job!=null,last,job==null?default:UndoLog.Clock()-job.At,page,named);
        switch(choice){
            case UndoChoice.NotMine:return null;
            case UndoChoice.Nothing:
                return UndoLog.LastChange() is {} only?"I can’t undo my last job. "+UndoRequest.Cannot(only.Steps):"I have no changes to undo. I remember them only while Godview is open.";
            case UndoChoice.Which:
                undoNamed=(job!,Environment.TickCount64);
                return $"Do you mean my last job ({job!.Steps.Last(s=>s.CanGoBack).Say}), or the app in front? Say “undo the job” or “press undo”.";
        }
        var steps=job!.Steps;
        if(UndoRequest.Question(steps,choice==UndoChoice.Ask) is string question){
            undoAsked=(job,steps);Ask(undoQuestion,45);
            return question;
        }
        await AllowWindowsStep(q,UndoRequest.Plan(steps),"Undo",token);
        return await RunUndo(job,steps,q,token);
    }
    async Task<string?> UndoReply(string q,string cmd,WindowsOpen open,CancellationToken token)
    {
        if(open.Window!=undoQuestion.Window || undoAsked is not {} asked)return null;
        undoAsked=null;
        // "Okay" may only mean that the question was heard. Ask it again.
        if(WindowsSettings.Words(cmd) is "ok" or "okay" or "alright" or "sure" && UndoRequest.Question(asked.Steps,true) is string again){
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
        UndoLog.Ways["setting"]=SettingBack;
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
    async Task<string?> SettingBack(UndoStep step,CancellationToken token)=>step.To switch{
        "volume" or "mute"=>await Task.Run(()=>Actions.Volume.PutBack(step),token),
        "wifi" or "bluetooth"=>await WindowsWork.RadioBack(step,token),
        _=>await Task.Run(()=>WindowsWork.BrightnessBack(step,token),token)};
}
