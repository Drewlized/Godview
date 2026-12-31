using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

// One desktop task, kept in memory so the person can take the controls and then
// say "continue". A takeover still ends the task. Nothing restarts by itself.
internal sealed class InterruptedTask(string goal,string? intended,nint window,uint process){
    readonly List<string> done=[];
    // Steps finished before the most recent takeover. These are never repeated.
    int earlier;
    bool resuming;
    internal string Goal=>goal;
    internal string? Intended=>intended;
    internal nint Window{get;private set;}=window;
    internal uint Process{get;private set;}=process;
    internal string? InFlight{get;private set;}
    internal long EndedAt{get;private set;}
    internal int Count=>done.Count;
    // What this job may save, what it read and what it pressed goes on after "continue", or the person's own document could be taken for the job's.
    internal LongTask? Job;
    internal List<string>? Pressed;
    // What the window was called at the last look. Another name after a takeover can be another document in it.
    string seen="";
    static string Named(string title)=>title.TrimStart('*',' ');
    internal void Looked(string title)=>seen=Named(title);
    internal bool OtherDocument(string title)=>seen!="" && seen!=Named(title);

    internal void Follow(nint next,uint owner){Window=next;Process=owner;}
    // Called at the last check before input is sent. Until then nothing happened.
    internal void Sending(string step)=>InFlight=step;
    internal void Finished(string step){done.Add(step);InFlight=null;}
    internal void Interrupted(long now)=>EndedAt=now;
    internal void Continued(){earlier=done.Count;InFlight=null;resuming=true;}
    // True once per continue, so an ordinary request never inherits old steps.
    internal bool TakeContinue(){bool once=resuming;resuming=false;return once;}

    // The last line keeps the planner from typing into a field that was focused
    // before the person used the PC.
    internal List<string> PlannerSteps()=>earlier==0?[]:[..done,TakeoverResume.Handover];
    internal bool Repeats(string step)=>!TakeoverResume.Repeatable(step) &&
        done.Take(earlier).Any(x=>TakeoverResume.Key(x)==TakeoverResume.Key(step));
}

internal static class TakeoverResume{
    internal const int Lifetime=5*60*1000,StepLimit=40; // LongTask.Most
    internal const string Handover="The person used the PC after these steps. Inspect the controls again.";
    const RegexOptions Options=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;

    // Whole requests only. "Continue the video" belongs to the player.
    internal static bool Asked(string text){
        string q=Regex.Replace(text.ToLowerInvariant(),@"[^\p{L}\p{N}]+"," ").Trim();
        q=Regex.Replace(q,@"^(?:(?:ok|okay|please|now|you can|can you|could you) )+|(?: (?:please|now))+$","");
        return Regex.IsMatch(q,@"^(?:continue|resume|carry on|keep going|go on)(?: (?:the|that|my|your) task| task| (?:from )?where you (?:left off|stopped))?$|^pick up where you (?:left off|stopped)$",Options);
    }

    // Safe to do twice. Everything else may have sent, bought, deleted or typed.
    internal static bool Repeatable(string step)=>
        Regex.IsMatch(step,@"^(?:Scroll |Switch to |Click (?:Edit|Document|TabItem) “)",RegexOptions.CultureInvariant) ||
        Regex.IsMatch(step,@"^Press (?:tab|shift\+tab|home|end|pageup|pagedown|left|right|up|down|ctrl\+f) in ",Options);

    // A window title can change between steps. Compare the action itself.
    internal static string Key(string step){
        int quoted=step.IndexOf("” in ",StringComparison.Ordinal);
        if(quoted>=0)return step[..(quoted+1)];
        int plain=step.IndexOf(" in ",StringComparison.Ordinal);
        return plain>=0?step[..plain]:step;
    }

    // What to add to the takeover message, and whether "continue" is available.
    internal static (bool Keep,string Text) Offer(InterruptedTask task,bool eligible){
        if(task.InFlight is {} step && !Repeatable(step))
            return (false," Check whether this finished before asking again: "+Key(step)+".");
        if(!eligible || task.Count>=StepLimit)return (false,"");
        return (true," Say or type “continue” when you want me to pick it up.");
    }

    internal enum Answer{Continue,Wait,Drop}
    internal static (Answer Kind,string Text) Decide(InterruptedTask task,long now,nint front,uint owner,string title){
        if(now-task.EndedAt>Lifetime)return (Answer.Drop,"That task stopped more than five minutes ago. Please ask for it again.");
        if(owner==0 || owner!=task.Process)return (Answer.Drop,"The window for that task is gone. Please ask for it again.");
        if(front!=task.Window)return (Answer.Wait,"That task was in “"+title+"”. Bring it to the front, then say or type “continue”.");
        return (Answer.Continue,"");
    }
}
