using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;

namespace DrewOrbit;

internal enum JobQuestion{Name,Keep,Delete,Run}
// One open question about a job. It lives in WindowsOpen, with every other question, so the
// same rules decide who may answer it and for how long.
internal sealed record JobOpen(JobQuestion Kind,JobRecorder.Draft? Draft=null,ShownRun? Run=null,JobStop Why=JobStop.Finished,ShownJob? Job=null,bool Again=false);

// Dispatcher-owned. "Watch me do this", "done", a name, and later "do my report job".
// Replies are shown and spoken here, and never become part of what a model is asked next.
public partial class Popup{
    readonly JobStore jobs=new(Path.Combine(Folder,"shown-jobs.bin"),
        data=>ProtectedData.Protect(data,null,DataProtectionScope.CurrentUser),
        data=>ProtectedData.Unprotect(data,null,DataProtectionScope.CurrentUser));
    JobWatch? jobWatch;
    JobSign? jobSign;
    DispatcherTimer? jobClock;
    string jobName="";
    long jobStarted;
    // WindowsTurn answers for jobs only when it is asked from here, so a reply stays out of model requests.
    bool jobTurn;
    // Shown, but without a name yet. It is saved, or gone with "don't save", "stop" and quitting.
    JobRecorder.Draft? jobDraft;
    JobNameWindow? jobNaming;
    // A repeat that waits after other work. Only "continue my report job" goes on with it.
    ShownRun? jobWaiting;
    long jobWaitingUntil;
    const int JobMinutes=15,JobIdleMinutes=30;
    // While a job is shown or asks something, words are not a request yet.
    bool JobListening=>jobWatch!=null || Now<windowsOpenUntil && windowsOpen.Job!=null;

    // Null means "not mine, carry on". An answer goes through WindowsTurn, where the click rule is.
    async Task<string?> JobTurn(string q,IntPtr target,WindowsOpen asked,CancellationToken token){
        if(StopWords(Actions.CommandText(q).TrimEnd('.','?','!')))return null;
        try{
            if(jobWatch!=null)return JobWatching(q);
            if(asked.Job==null && !JobAsked(q))return null;
            jobTurn=true;
            // A new job request is never the answer to another open question.
            try{return await WindowsTurn(q,target,asked.Job==null?nothingOpen:asked,token);}finally{jobTurn=false;}
        }catch(Exception ex) when(StorageProblem(ex)){
            return "I couldn’t read or change your saved jobs. Nothing was removed.";
        }finally{
            // The question for a name ran out or something else was said. The job isn't lost.
            if(windowsOpen.Job==null && !token.IsCancellationRequested)NameJob();
        }
    }
    static readonly IReadOnlyList<string> noNames=Array.Empty<string>();
    IReadOnlyList<string> JobNames(){
        try{return jobs.List().Select(j=>j.Name).ToList();}
        catch(Exception ex) when(StorageProblem(ex)){return noNames;}
    }
    bool JobAsked(string q)=>JobPhrases.Maybe(q) && JobPhrases.Read(q,JobNames()).Ask!=JobAsk.None;

    async Task<string?> JobAnswer(string q,JobOpen? open,CancellationToken token){
        if(open!=null && await JobReplyTo(q,open,token) is string answer)return answer;
        var (ask,name,to)=JobPhrases.Read(q,JobNames());
        switch(ask){
            case JobAsk.Watch:return JobStart(name);
            case JobAsk.List:return JobList();
            case JobAsk.Unknown:
                var known=JobNames();
                return known.Count==0?"I don’t know that job yet. Say “watch me do this” and show me once.":"I don’t know a job called “"+name+"”. I know "+string.Join(", ",known.Take(6).Select(n=>"“"+n+"”"))+".";
            case JobAsk.Show when jobs.Find(name) is {} shown:
                OpenJobs(shown.Id);
                return $"“{shown.Name}” has {JobSteps(shown.Steps.Count)}. You can change them in the window I opened.\n\n{JobRules.List(shown)}";
            case JobAsk.Delete when jobs.Find(name) is {} gone:
                Ask(new(null,0,null,false,Job:new(JobQuestion.Delete,Job:gone)),45);
                return "Delete “"+gone.Name+"”? It can’t be brought back.";
            case JobAsk.Rename when jobs.Find(name) is {} old:
                if(JobPhrases.Name(to) is not {} next)return "I can’t use that name. Try a short one.";
                return jobs.Change(old,old with{Name=next})?"“"+old.Name+"” is now called “"+next+"”.":"That job just changed. Please say it again.";
            case JobAsk.GoOn:
                if(jobWaiting is not {} waiting || Now>jobWaitingUntil || name.Length>0 && JobRules.Plain(name)!=JobRules.Plain(waiting.Job.Name))return "No job is waiting to go on.";
                waiting.Reset();
                if(waiting.Sent)waiting.GoOn(false);
                return await JobPlay(q,waiting,token);
            case JobAsk.Run when jobs.Find(name) is {} job:
                // Everything the job may do is shown before the first step when automatic actions are off.
                if(Navigate.IsChecked!=true)await Review(q,"Do “"+job.Name+"”?\n"+JobRules.List(job),"Do it",token);
                return await JobPlay(q,new(job),token);
            default:return null;
        }
    }
    static string JobSteps(int n)=>n==1?"1 step":n+" steps";

    // --- Watching
    string JobStart(string name){
        jobWaiting=null;DropDraftJob();jobName=name;jobStarted=Now;
        JobSign? sign=null;
        try{
            // The sign comes first. Without it nothing is watched.
            sign=new(()=>JobFinished(true),()=>{ForgetJobs();Caption("I stopped watching. Nothing was saved.");},()=>jobWatch?.Away(jobWatch.State!="Not looking"));
            sign.Show();
            jobWatch=JobWatch.Make(()=>Dispatcher.BeginInvoke(JobSignText));
        }catch(Exception ex) when(ex is InvalidOperationException or System.ComponentModel.Win32Exception){sign?.Close();return ex.Message;}
        jobSign=sign;
        jobClock??=new(){Interval=TimeSpan.FromMilliseconds(500)};
        jobClock.Tick-=JobTick;jobClock.Tick+=JobTick;jobClock.Start();
        JobSignText();
        return "I’m watching. Do the job, then say “done”. I skip passwords, payments and private windows. Say “look away” for anything else that’s private.";
    }
    void JobSignText(){if(jobWatch!=null)jobSign?.Say(jobWatch.State,jobWatch.Count,jobWatch.Looking);}
    void JobTick(object? sender,EventArgs e){
        if(jobWatch==null){jobClock?.Stop();return;}
        // No sign, no watching.
        if(jobSign?.InSight!=true){ForgetJobs();Caption("I stopped watching, because the sign was gone. Nothing was saved.");return;}
        if(jobWatch.Full || Now-jobStarted>JobMinutes*60000L){JobFinished(false);return;}
        jobSign.Follow();JobSignText();
    }
    // Everything said meanwhile stays out of the job and isn't carried out.
    string JobWatching(string q){
        switch(JobPhrases.Watching(q)){
            case JobAsk.Done:return JobDone("");
            case JobAsk.Forget:ForgetJobs();return "Okay. I stopped watching and saved nothing.";
            case JobAsk.Pause:jobWatch!.Away(true);return "I’m not looking. Say “keep watching” when I can look again.";
            case JobAsk.Resume:jobWatch!.Away(false);return "I’m watching again.";
            default:Caption("Watching · say “done” when you’re finished");return "";
        }
    }
    JobRecorder.Draft? EndWatching(){
        var draft=jobWatch?.Finish();
        jobWatch=null;jobClock?.Stop();
        var sign=jobSign;jobSign=null;sign?.Close();
        return draft;
    }
    string JobDone(string before){
        if(EndWatching() is not {} draft)return "I wasn’t watching.";
        string missed=draft.LeftOut==0?"":draft.LeftOut==1?" One click wasn’t on anything I could name, so it isn’t in the job.":$" {draft.LeftOut} clicks weren’t on anything I could name, so they aren’t in the job.";
        if(draft.Steps.All(s=>s.Do==JobDo.Yours))return before+"I didn’t see a step that I could repeat, so I saved nothing."+missed;
        string list="\n\n"+JobRules.List(new(Guid.Empty,"",default,draft.Steps));
        jobDraft=draft;
        if(jobName.Length>0 && jobs.Find(jobName)==null)return before+JobSave(jobName,draft,missed)+list;
        Ask(new(null,0,null,false,Job:new(JobQuestion.Name,draft)),180);
        return before+"I saw "+JobSteps(draft.Steps.Count)+"."+missed+" What should I call this job?"+list;
    }
    // The button on the sign, or a limit. The name can be said or typed.
    void JobFinished(bool asked){
        string reply;
        try{reply=JobDone(asked?"":"I stopped watching, because this job is long. ");}
        catch(Exception ex) when(StorageProblem(ex) || ex is InvalidOperationException){reply=ex is InvalidOperationException?ex.Message:"I couldn’t read your saved jobs.";}
        Thread("Show once",reply);Caption(JobSaid(reply));
        if(!Live || windowsOpen.Job==null)NameJob();
    }
    void NameJob(){
        if(jobDraft is not {} draft || jobNaming!=null)return;
        jobNaming=new($"What should I call the job you showed me? It has {JobSteps(draft.Steps.Count)}.",name=>{
            if(JobPhrases.Name(name) is not {} good)return "Use a short name, such as “report”.";
            try{
                if(jobs.Find(good)!=null)return "You already have a job with that name.";
                DropWindowsQuestion();
                string saved=JobSave(good,draft,"");
                Thread("Show once",saved);Caption(JobSaid(saved));return null;
            }catch(InvalidOperationException ex){return ex.Message;}
            catch(Exception ex) when(StorageProblem(ex)){return "It couldn’t be saved. Please try again.";}
        },()=>{
            jobNaming=null;
            if(!ReferenceEquals(jobDraft,draft))return;
            jobDraft=null;if(windowsOpen.Job?.Kind==JobQuestion.Name)windowsOpen=nothingOpen;
            Caption("I saved nothing.");
        });
        jobNaming.Show();
    }
    void DropDraftJob(){jobDraft=null;jobNaming?.Close();}
    // Calls for a name that is free. The caller asked about a taken one.
    string JobSave(string name,JobRecorder.Draft draft,string note)=>
        jobs.Add(name,draft.Steps,DateTimeOffset.UtcNow) is {} job?JobSaved(job,draft,note):"You already have a job called “"+name+"”.";
    string JobSaved(ShownJob job,JobRecorder.Draft draft,string note){
        DropDraftJob();
        string use="Say “do my "+job.Name+" job” when you want it.";
        if(draft.Words.Count==0)return "I saved it as “"+job.Name+"”."+note+" "+use;
        Ask(new(null,0,null,false,Job:new(JobQuestion.Keep,draft,Job:job)),120);
        var fields=draft.Words.Keys.Order().Select(i=>JobRules.Field(job.Steps[i])).Distinct().ToArray();
        return $"I saved it as “{job.Name}”.{note} You typed in {string.Join(" and ",fields.Take(3))}{(fields.Length>3?" and more":"")}. Should I keep those words, or ask you each time?\n\n"+
            string.Join("\n",draft.Words.OrderBy(w=>w.Key).Select(w=>JobRules.Field(job.Steps[w.Key])+": “"+w.Value+"”"));
    }
    // Stop, Esc, quitting and the settings windows end all of it.
    void ForgetJobs(){
        jobWaiting=null;
        if(jobWatch!=null)EndWatching();
        DropDraftJob();
    }

    // --- Answers
    async Task<string?> JobReplyTo(string q,JobOpen open,CancellationToken token){
        string cmd=Actions.CommandText(q);
        bool? yes=WindowsControl.YesNo(cmd);
        void Repeat(JobOpen again)=>Ask(new(null,0,null,false,Job:again),120);
        switch(open.Kind){
            case JobQuestion.Name:
                if(JobPhrases.Watching(q)==JobAsk.Forget || yes==false){DropDraftJob();return "Okay. I saved nothing.";}
                bool replace=open.Job!=null && (yes==true || JobRules.Plain(cmd) is "replace it" or "replace" or "replace that");
                string? name=replace?open.Job!.Name:KnownAction(q) || JobAsked(q) || Regex.IsMatch(cmd,@"(?i)^(?:what|who|when|where|why|how|can|could|would|will|is|are|do|does|did|open|show me|tell me)\b")?null:JobPhrases.Name(q);
                if(name==null){
                    // One more try. After that the words are more likely about something else.
                    if(open.Again)return null;
                    Repeat(open with{Again=true});return "I need a short name first, such as “report”. What should I call this job?";
                }
                if(!replace && jobs.Find(name) is {} taken){
                    Repeat(open with{Job=taken,Again=false});return "You already have a job called “"+taken.Name+"”. Say “replace it”, or give me another name.";
                }
                if(replace){
                    // One change of the file, so the old steps are never lost without the new ones.
                    var next=open.Job! with{Steps=open.Draft!.Steps,Saved=DateTimeOffset.UtcNow};
                    return jobs.Change(open.Job,next)?JobSaved(next,open.Draft,""):"That job just changed, so I left it. Please give this one a name.";
                }
                return JobSave(name,open.Draft!,"");
            case JobQuestion.Keep:
                if(JobPhrases.SaysKeep(q)){
                    var steps=open.Job!.Steps.Select((s,i)=>open.Draft!.Words.TryGetValue(i,out var words)?s with{Words=words}:s).ToList();
                    return jobs.Change(open.Job,open.Job with{Steps=steps})?"I’ll use those words every time. Say “do my "+open.Job.Name+" job” when you want it.":"That job just changed, so I’ll ask you each time.";
                }
                if(yes==false || JobPhrases.SaysAsk(q))return "I’ll ask you each time. Say “do my "+open.Job!.Name+" job” when you want it.";
                if(yes==true && !open.Again){Repeat(open with{Again=true});return "Say “keep them” or “ask me”.";}
                return null;
            case JobQuestion.Delete:
                if(yes==null)return null;
                return yes==false?"Okay. I kept it.":jobs.Delete(open.Job!.Id)?"I deleted “"+open.Job.Name+"”.":"That job is already gone.";
        }
        var run=open.Run!;
        string Ended()=>"Okay. I stopped before step "+(run.At+1)+" of “"+run.Job.Name+"”.";
        switch(open.Why){
            case JobStop.Fill:
                if(JobPhrases.SaysLeaveEmpty(q)){run.Skip();break;}
                if(yes==false){jobWaiting=null;return Ended();}
                string words=q.Trim();
                // Speech ends a short phrase with a period that nobody said.
                if(words.EndsWith('.') && words.IndexOf('.')==words.Length-1 && words.Split(' ').Length<=6)words=words[..^1];
                if(SpokenRepair.Unquote(words) is {Length:>0} literal)words=literal;
                if(!JobRules.Typeable(words)){Ask(new(null,0,null,false,Job:open),600);return "I can type one line of up to "+JobRules.MaxWords+" characters. What should it say?";}
                run.Fill(words);break;
            case JobStop.Approve or JobStop.Replace:
                if(yes==null)return null;
                if(yes==false){jobWaiting=null;return Ended();}
                // Automatic actions may be off by now. Then only the button allows the step.
                if(open.Why==JobStop.Replace)run.Replace();else if(Navigate.IsChecked==true)run.Approve();
                break;
            default:
                if(yes==false && !JobPhrases.SaysGoOn(q)){jobWaiting=null;return Ended();}
                if(JobPhrases.SaysAgain(q)){run.Again();break;}
                if(!JobPhrases.SaysGoOn(q)){
                    if(yes!=true)return null;
                    Ask(new(null,0,null,false,Job:open),600);return "Say “continue” to go on, or “try again”.";
                }
                if(run.Sent)run.GoOn(open.Why!=JobStop.Takeover);
                else if(open.Why!=JobStop.Takeover)run.Skip();
                break;
        }
        return await JobPlay(q,run,token);
    }

    // --- Repeating
    async Task<string> JobPlay(string q,ShownRun run,CancellationToken token){
        UndoLog.Begin(""); // "Undo that" may not mean the job before this one.
        cancelKey=cancelKey||RegisterHotKey(handle,2,0x4000,27);
        jobWaiting=run;jobWaitingUntil=Now+JobIdleMinutes*60000L;
        State(2,"Acting");
        var hands=await JobHands.Start(this,previous,TaskCheckpoint,RequireReadyToDispatch,token);
        while(true){
            var reply=await run.Go(hands,(i,step)=>{Flow(0,$"job step {i+1} of {run.Job.Steps.Count}");Caption($"Step {i+1} of {run.Job.Steps.Count} · {step}");},token);
            token.ThrowIfCancellationRequested();
            Flow(0,"job "+reply.Why);
            if(reply.Why==JobStop.Finished){jobWaiting=null;return reply.Text;}
            // With automatic actions off, a step that asks needs its button, as everywhere else.
            if(reply.Why==JobStop.Approve && Navigate.IsChecked!=true){
                await Review(q,reply.Text,"Allow step",token);
                run.Approve();State(2,"Acting");
                hands=await JobHands.Start(this,previous,TaskCheckpoint,RequireReadyToDispatch,token);
                continue;
            }
            Ask(new(null,0,null,false,Job:new(JobQuestion.Run,Run:run,Why:reply.Why)),reply.Why is JobStop.Approve or JobStop.Replace?45:600);
            return reply.Text;
        }
    }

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

    // --- The list
    JobsWindow? jobsWindow;
    string JobList(){
        var all=jobs.List();
        if(all.Count==0)return "I don’t know any jobs yet. Say “watch me do this” and show me once.";
        OpenJobs();
        return $"I know {(all.Count==1?"1 job":all.Count+" jobs")}: {string.Join(", ",all.Take(8).Select(j=>"“"+j.Name+"”"))}{(all.Count>8?" and more":"")}.";
    }
    void OpenJobs(Guid select=default){
        if(jobsWindow==null){jobsWindow=new(jobs);jobsWindow.Closed+=(_,_)=>jobsWindow=null;jobsWindow.Show();}
        jobsWindow.Select(select);jobsWindow.Activate();
    }
}
