using System;
using System.Threading.Tasks;

namespace DrewOrbit;

// Dispatcher-owned, except Sending, which the awaited action worker calls.
public partial class Popup{
    InterruptedTask? workingTask,interruptedTask;

    // The task Operate is about to work on, new or continued.
    InterruptedTask TrackTask(string goal,string? intended,nint window){
        var task=workingTask;
        if(task==null || !task.TakeContinue() || task.Goal!=goal || task.Window!=window)
            task=workingTask=new(goal,intended,window,Desktop.WindowOwner(window));
        return task;
    }

    // Call after the takeover has ended the task and cleared the queue.
    string OfferContinue(){
        var task=workingTask;workingTask=null;
        if(task==null)return "";
        bool eligible=!Sensitive(task.Goal) && !DraftEvidence.IsDraft(task.Goal) && !Desktop.AtPointer(task.Goal);
        var (keep,text)=TakeoverResume.Offer(task,eligible);
        if(keep){
            task.Interrupted(Now);interruptedTask=task;
            _=ForgetInterrupted(task,task.EndedAt);
        }
        return text;
    }
    async Task ForgetInterrupted(InterruptedTask task,long ended){
        await Task.Delay(TakeoverResume.Lifetime);
        if(interruptedTask==task && task.EndedAt==ended)interruptedTask=null;
    }

    // Only the next request can continue the task. Any other request drops it.
    // Returns a reply, or null to go on. Continued is set when the task resumes.
    string? ContinueTurn(string words,nint front,bool allowed,out InterruptedTask? continued,bool byItself=false){
        continued=null;workingTask=null;
        // A timer or "every time Spotify opens" came in between. Nobody asked for something else, so "continue" still counts.
        if(byItself)return null;
        var task=interruptedTask;interruptedTask=null;
        if(task==null || !allowed || !TakeoverResume.Asked(words))return null;
        var (kind,text)=TakeoverResume.Decide(task,Now,front,Desktop.WindowOwner(task.Window),Desktop.Name(task.Window));
        if(kind==TakeoverResume.Answer.Wait)interruptedTask=task;
        if(kind!=TakeoverResume.Answer.Continue)return text;
        task.Continued();
        continued=workingTask=task;
        return null;
    }
}
public static partial class Desktop{
    internal static uint WindowOwner(nint window){
        GetWindowThreadProcessId(window,out uint process);
        return process;
    }
}
