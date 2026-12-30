using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

// What routines need around them while jobs that were shown are not here yet. Teaching by showing
// brings JobTurn.cs, which does all of this for both. That update removes this file.
internal enum JobQuestion{Delete,Save,Change}
internal enum JobStop{Finished,Fill,Takeover}
// One open question about a routine. It lives in WindowsOpen, with every other question, so the
// same rules decide who may answer it and for how long.
internal sealed record JobOpen(JobQuestion Kind,JobStop Why=JobStop.Finished,ShownJob? Job=null,bool Again=false,RoutineOpen? Routine=null);

public partial class Popup{
    readonly JobStore jobs=new(Path.Combine(Folder,"shown-jobs.bin"),
        data=>ProtectedData.Protect(data,null,DataProtectionScope.CurrentUser),
        data=>ProtectedData.Unprotect(data,null,DataProtectionScope.CurrentUser));
    const int JobIdleMinutes=30;
    static readonly IReadOnlyList<string> noNames=Array.Empty<string>();
    // WindowsTurn answers for routines only when it is asked from here, so a reply stays out of model requests.
    bool jobTurn;
    // "Change it" and "forget it" mean the routine that was just used.
    Guid jobLast;
    long jobLastUntil;
    void JobIsLast(ShownJob job){jobLast=job.Id;jobLastUntil=Now+JobIdleMinutes*60000L;}
    IReadOnlyList<string> JobNames()=>NewParts.Routines?RoutineNames():noNames;
    // "Do my morning routine" and "rename my morning routine" are said as for a job.
    bool JobAsked(string q)=>NewParts.Routines && JobPhrases.Maybe(q) && JobPhrases.Read(q,JobNames()).Ask is JobAsk.Run or JobAsk.Show or JobAsk.Delete or JobAsk.Rename;

    // Null means "not mine, carry on". An answer goes through WindowsTurn, where the click rule is.
    async Task<string?> JobTurn(string q,IntPtr target,WindowsOpen asked,CancellationToken token){
        if(StopWords(Actions.CommandText(q).TrimEnd('.','?','!')))return null;
        bool own=RoutineOwns(token);
        var runs=routine;
        try{
            if(!own && RoutineHears(q,asked) is string heard)return heard;
            if(own){jobLast=default;return null;}
            if(asked.Job==null && !JobAsked(q) && !RoutineAsked(q)){jobLast=default;return null;}
            // Another voice in the room, or a video, can say a name. While something else plays, the start needs a click.
            if(asked.Click && RoutineStarts(q) is {} start){await Review(q,"Start “"+start+"”?","Start",token,true);asked=asked with{Click=false};}
            // The same for changing what one is called.
            if(asked is {Job:null,Click:true} && JobAsked(q) && JobPhrases.Read(q,JobNames()) is {Ask:JobAsk.Rename} other)await Review(q,"Rename “"+other.Name+"”?","Rename",token,true);
            jobTurn=true;
            // A new request about a routine is never the answer to another open question.
            try{
                string? answer=await WindowsTurn(q,target,asked.Job==null?nothingOpen:asked,token);
                if(asked.Job!=null && runs!=null && routine==runs && routineReply==null)RoutineStop();
                return answer;
            }finally{jobTurn=false;}
        }catch(Exception ex) when(StorageProblem(ex)){
            return "I couldn’t read or change your saved routines. Nothing was removed.";
        }
    }
    async Task<string?> JobAnswer(string q,JobOpen? open,CancellationToken token){
        if(open is {Kind:JobQuestion.Delete,Job:{} gone}){
            bool? yes=WindowsControl.YesNo(Actions.CommandText(q));
            if(yes==false)return "Okay. I kept it.";
            if(yes==true){
                RoutineChanged(gone.Id);
                return jobs.Delete(gone.Id)?"I deleted “"+gone.Name+"”.":"That routine is already gone.";
            }
            open=null;
        }
        if(await RoutineAnswer(q,open,token) is string routine)return routine;
        if(!JobAsked(q))return null;
        var (ask,name,to)=JobPhrases.Read(q,JobNames());
        if(jobs.Find(name) is not {} job || !RoutineText.Is(job))return null;
        switch(ask){
            case JobAsk.Run:return RoutineStart(job);
            case JobAsk.Show:JobIsLast(job);return $"“{job.Name}” does this: {string.Join(", ",job.Steps.Select(s=>s.Name))}.\n\n"+RoutineText.List(job.Steps.Select(s=>s.Name).ToList());
            case JobAsk.Delete:
                Ask(new(null,0,null,false,Job:new(JobQuestion.Delete,Job:job)),45);
                return "Delete “"+job.Name+"”? It can’t be brought back.";
            default:
                if(JobPhrases.Name(to) is not {} next)return "I can’t use that name. Try a short one.";
                if(await RoutineName(job,next,token) is string no)return no;
                RoutineChanged(job.Id);
                return jobs.Change(job,job with{Name=next})?"“"+job.Name+"” is now called “"+next+"”.":"That routine just changed. Please say it again.";
        }
    }
    // Stop, Esc, quitting and the settings windows end it.
    void ForgetJobs(){jobLast=default;routine=routineWaiting=null;}

    // The part before the empty line is said. The list of steps is only shown.
    static string JobSaid(string reply)=>reply.Split("\n\n")[0];
    async Task SayJob(string q,string reply,CancellationToken token){
        if(reply.Length==0)return;
        string said=JobSaid(reply);
        Thread(q,reply);Attach(0);
        if(Live)Caption(said);
        if(Speak.IsChecked!=true || pendingTurns.Count>0 || speakerPending>0 || heard!="")return;
        State(3,"Speaking");FollowWords(said);
        echo=said;echoEnd=Now+1300;
        try{await voice.SpeakAsync(said,v=>{if(!token.IsCancellationRequested)Orb.Input=SmallOrb.Input=v;},token);}
        catch(Exception) when(!token.IsCancellationRequested){Question.Text="Playback unavailable · check audio settings";}
        finally{if(echo==said)echoEnd=Now+1200;}
    }
}
