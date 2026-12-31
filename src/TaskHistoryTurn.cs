using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace DrewOrbit;

// Dispatcher-owned. History is optional, so a storage problem never stops a task.
public partial class Popup{
    readonly TaskHistory pastTasks=new(Path.Combine(Folder,"task-history.bin"),
        data=>ProtectedData.Protect(data,null,DataProtectionScope.CurrentUser),
        data=>ProtectedData.Unprotect(data,null,DataProtectionScope.CurrentUser));
    readonly Dictionary<int,Guid> recordedTurns=new();
    // Windows says it in two ways: the handle is full, and the disk is full.
    static bool DiskFull(Exception ex)=>ex is IOException && (ex.HResult&0xFFFF) is (39 or 112);
    static bool StorageProblem(Exception ex)=>ex is IOException or UnauthorizedAccessException or CryptographicException or JsonException or InvalidDataException;

    // Returns a reply, or null to continue. Resuming replaces the request, which
    // then passes every normal check as if it had just been asked.
    string? HistoryTurn(ref string request){
        string? command=TaskHistoryRules.Command(Actions.CommandText(request));
        var past=command==null?TaskRecall.Read(Actions.CommandText(request),DateTimeOffset.UtcNow,TimeZoneInfo.Local):null;
        if(command==null && past==null)return null;
        // The last hour of the talk goes with it.
        if(command is "clear" or "off")conversation.Clear();
        try{
            if(command=="on"){
                pastTasks.TurnOn();
                return "Task history is on. For 7 days it keeps what you asked for, with the apps I opened and the names of common buttons I pressed, like Save or Next. It is encrypted on this PC for your Windows account. Words you search for or ask me to type, write or send are left out. Requests that mention things like passwords, bank details or email addresses are skipped.";
            }
            if(command=="off"){pastTasks.TurnOff();return "Task history is off and deleted.";}
            if(!pastTasks.Enabled)return "Task history is off. Say “turn on task history” to start saving it on this PC.";
            if(past!=null)return TaskRecall.Answer(past,pastTasks.List(),DateTimeOffset.UtcNow,TimeZoneInfo.Local);
            if(command=="clear"){pastTasks.Clear();return "Task history cleared.";}
            var items=pastTasks.List();
            if(command=="show")return TaskHistoryRules.Describe(items,DateTimeOffset.UtcNow);
            var task=TaskHistoryRules.Unfinished(items);
            var (again,reply)=TaskHistoryRules.Resume(task,DateTimeOffset.UtcNow);
            if(again==null)return reply;
            pastTasks.Remove(task!.Id);
            request=again;
            return null;
        }catch(Exception ex) when(StorageProblem(ex)){
            return "I couldn’t read or change task history. Say “clear task history” to start over.";
        }
    }

    // Entries past their 7 days leave the disk even if history is never opened again.
    void HistoryPrune(){
        if(check || fieldMode)return;
        try{pastTasks.Prune();}
        catch(Exception ex) when(StorageProblem(ex)){Flow(0,"task history unavailable");}
    }

    void HistoryBegin(int turn,string request,IntPtr window){
        if(check || fieldMode || !pastTasks.Enabled || Desktop.KeepsNothing(window) || Sensitive(request) || Intent.IsDiscussion(request) ||
           !Regex.IsMatch(Actions.CommandText(request),@"(?i)^(?:please )?"+GuardedAction+@"\b"))return;
        try{if(pastTasks.Begin(request,asSaid.Said is {} said && Sensitive(said)?"":asSaid.Said) is Guid id)recordedTurns[turn]=id;}
        catch(Exception ex) when(StorageProblem(ex)){Flow(turn,"task history unavailable");}
    }
    void HistoryChange(int turn,Action<Guid> change){
        if(!recordedTurns.TryGetValue(turn,out var id))return;
        try{change(id);}
        catch(Exception ex) when(StorageProblem(ex)){Flow(turn,"task history unavailable");}
    }
    void HistoryTrace(int turn)=>HistoryChange(turn,id=>pastTasks.Trace(id));
    // Recorded before input is sent, so an interrupted step counts as possibly done.
    void HistoryStep(int turn,string description){
        learnSteps.Add(description);
        HistoryChange(turn,id=>pastTasks.Add(id,TaskHistoryRules.Step(description,text=>Sensitive(text) || Desktop.Sensitive(text))));
    }
    void HistoryComplete(int turn)=>HistoryChange(turn,id=>pastTasks.Finish(id,TaskOutcome.Complete));
    // The first ending counts. A completed task stays complete.
    void HistoryEnded(int turn,TaskOutcome outcome=TaskOutcome.Ended){
        HistoryChange(turn,id=>pastTasks.Finish(id,outcome));
        recordedTurns.Remove(turn);
    }
}
