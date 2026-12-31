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

internal enum JobQuestion{Name,Keep,Delete,Run,Save,Change,Mean,Mend}
// One open question about a job. It lives in WindowsOpen, with every other question, so the
// same rules decide who may answer it and for how long. Heard: words that wait for a "yes" before they are used.
internal sealed record JobOpen(JobQuestion Kind,JobRecorder.Draft? Draft=null,ShownRun? Run=null,JobStop Why=JobStop.Finished,ShownJob? Job=null,bool Again=false,RoutineOpen? Routine=null,string? Heard=null){
    // A change of one step that waits for a yes: the job after it, which step, and what it becomes. Many: how many steps take its place.
    internal ShownJob? Next{get;init;}internal int Step{get;init;}internal ShownStep? Made{get;init;}internal int Many{get;init;}=1;
}

// Dispatcher-owned. "Watch me do this", "done", a name, and later "do my report job".
// Replies are shown and spoken here, and never become part of what a model is asked next.
public partial class Popup{
    readonly JobStore jobs=new(Path.Combine(Folder,"shown-jobs.bin"),
        data=>ProtectedData.Protect(data,null,DataProtectionScope.CurrentUser),
        data=>ProtectedData.Unprotect(data,null,DataProtectionScope.CurrentUser));
    JobWatch? jobWatch;
    JobSign? jobSign;
    bool jobHid;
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

    // An answer about a job and a step of a routine are no new requests, so nobody asks first whether only the page said them.
    bool JobHearsFirst(WindowsOpen asked,CancellationToken token)=>asked.Job!=null || RoutineOwns(token);
    // Null means "not mine, carry on". An answer goes through WindowsTurn, where the click rule is.
    async Task<string?> JobTurn(string q,IntPtr target,WindowsOpen asked,CancellationToken token){
        if(StopWords(Actions.CommandText(q).TrimEnd('.','?','!')))return null;
        bool own=RoutineOwns(token);
        var runs=routine;
        try{
            if(!own && RoutineHears(q,asked) is string heard)return heard;
            if(own && !RoutineStepIsJob(q)){jobLast=default;return null;}
            if(jobWatch!=null)return JobWatching(q,asked.Click);
            if(!NewParts.Jobs && JobPhrases.Maybe(q) && JobPhrases.Read(q,noNames).Ask is JobAsk.Watch or JobAsk.List)return JobsOff;
            if(asked.Job==null && !JobAsked(q) && !RoutineAsked(q)){jobLast=default;return null;}
            // Another voice in the room, or a video, can say a name. While something else plays, the start needs a click.
            if(asked.Click && RoutineStarts(q) is {} start){await Review(q,"Start “"+start+"”?","Start",token,true);asked=asked with{Click=false};}
            // The same for a job, and for changing what one is called.
            if(asked is {Job:null,Click:true} && JobStarts(q) is {} begin)await Review(q,begin,"Start",token,true);
            jobTurn=true;
            // A new job request is never the answer to another open question.
            try{
                string? answer=await WindowsTurn(q,target,asked.Job==null?nothingOpen:asked,token);
                // It was no answer to the question of a shown job, so it was something new.
                if(!own && asked.Job!=null && runs!=null && routine==runs && routineReply==null)RoutineStop();
                return answer;
            }finally{jobTurn=false;}
        }catch(Exception ex) when(StorageProblem(ex)){
            return "I couldn’t read or change your saved jobs. Nothing was removed.";
        }finally{
            // The question for a name ran out or something else was said. The job isn't lost.
            if(windowsOpen.Job==null && !token.IsCancellationRequested)NameJob();
        }
    }
    // "Do the same with the Smith file" means the job that was just shown or repeated, and only right after it.
    Guid jobLast;
    long jobLastUntil;
    string[] jobLastFiles=[]; // Only for "this other file".
    void JobIsLast(ShownJob job){if(jobLast!=job.Id)jobLastFiles=[];jobLast=job.Id;jobLastUntil=Now+JobIdleMinutes*60000L;}
    JobWant? JobWanted(string q,IReadOnlyList<string> names)=>JobWith.Read(JobValue.Plain(q),names) is {} want && (want.Job.Length>0 || jobLast!=default && Now<=jobLastUntil)?want:null;
    internal IExplorer JobExplorer=>explorer;
    static readonly IReadOnlyList<string> noNames=Array.Empty<string>();
    const string JobsOff="I can learn a job when you show it once, but that is switched off. Turn on “Learn jobs you show once” in Settings.";
    // A name that belongs to a part that is switched off means nothing.
    IReadOnlyList<string> JobNames(){
        try{return jobs.List().Where(j=>RoutineText.Is(j)?NewParts.Routines:NewParts.Jobs).Select(j=>j.Name).ToList();}
        catch(Exception ex) when(StorageProblem(ex)){return noNames;}
    }
    bool JobAsked(string q){
        if(JobGuessed(q)!=null || JobFixed(q)!=null)return true;
        if(!JobPhrases.Maybe(q))return false;
        var names=JobNames();
        var ask=JobPhrases.Read(q,names).Ask;
        return ask!=JobAsk.None && (NewParts.Jobs || ask is not (JobAsk.Unknown or JobAsk.GoOn or JobAsk.Watch or JobAsk.List)) || NewParts.Jobs && JobWanted(q,names)!=null;
    }
    // What another voice must not start. Null for words that change nothing.
    string? JobStarts(string q){
        if(JobFixed(q) is {} fix)return "Change a step of “"+(fix.Job?.Name??fix.Fix.Job)+"”?";
        if(!JobPhrases.Maybe(q))return JobGuessed(q) is {} meant?"Start “"+(meant.Job?.Name??"a job")+"”?":null;
        var names=JobNames();
        if(NewParts.Jobs && JobWanted(q,names) is {} want)return want.Job.Length>0?"Do “"+want.Job+"”?":"Do that job again?";
        var (ask,name,_)=JobPhrases.Read(q,names);
        return ask switch{JobAsk.Watch when NewParts.Jobs=>"Watch what you do?",JobAsk.Run=>"Start “"+name+"”?",JobAsk.GoOn when NewParts.Jobs=>"Go on with the job?",JobAsk.Rename=>"Rename “"+name+"”?",_=>JobGuessed(q) is {} guess?"Start “"+(guess.Job?.Name??"a job")+"”?":null};
    }

    async Task<string?> JobAnswer(string q,JobOpen? open,CancellationToken token){
        if(open is null or {Routine:not null} && await RoutineAnswer(q,open,token) is string routine)return routine;
        // At a field, the words are what to type. Everywhere else they can be about the step itself.
        if(open is {Routine:null,Kind:JobQuestion.Run} waiting1 && waiting1.Why!=JobStop.Fill && JobMended(q,waiting1.Run) is string mended)return mended;
        if(open is {Routine:null} && await JobReplyTo(q,open,token) is string answer){routineReply=WindowsControl.YesNo(Actions.CommandText(q))??true;return answer;}
        if(open is {Routine:null} && await RoutineAnswer(q,null,token) is string other)return other;
        if(JobPhrases.Maybe(q) && JobWanted(q,JobNames()) is {} want)return await JobFor(q,want,token);
        if(JobMended(q,null) is string change)return change;
        var (ask,name,to)=JobPhrases.Read(q,JobNames());
        if(ask is JobAsk.None or JobAsk.Unknown && JobGuessed(q) is {} guess)return await JobMeant(q,guess,token);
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
                if(RoutineText.Is(old)){if(await RoutineName(old,next,token) is string no)return no;RoutineChanged(old.Id);}
                return jobs.Change(old,old with{Name=next})?"“"+old.Name+"” is now called “"+next+"”.":"That job just changed, so I left its name.";
            case JobAsk.GoOn:
                if(jobWaiting is not {} waiting || Now>jobWaitingUntil || name.Length>0 && JobRules.Plain(name)!=JobRules.Plain(waiting.Job.Name))return "No job is waiting to go on.";
                if(jobs.Find(waiting.Job.Id)==null){jobWaiting=null;return JobGone;}
                waiting.Reset();waiting.Resume();
                return await JobPlay(q,waiting,token);
            case JobAsk.Run when jobs.Find(name) is {} job && RoutineText.Is(job):return RoutineStart(job);
            case JobAsk.Run when jobs.Find(name) is {} job:return await JobRun(q,job,token);
            default:return null;
        }
    }
    async Task<string> JobRun(string q,ShownJob job,CancellationToken token){
        // A job with a file is about the one that is selected now.
        if(JobSlots.Files(job).Length>0)return await JobFor(q,new(job.Name,true,0,[],true),token,true);
        // Everything the job may do is shown before the first step when automatic actions are off.
        if(Navigate.IsChecked!=true)await Review(q,"Do “"+job.Name+"”?\n"+JobRules.List(job),"Do it",token);
        return await JobPlay(q,new(job),token);
    }
    // One repeat for each file or name. Anything that isn't clear ends it here, before the first step.
    async Task<string> JobFor(string q,JobWant want,CancellationToken token,bool plain=false){
        if((want.Job.Length>0?jobs.Find(want.Job):jobs.Find(jobLast)) is not {} job)return "I don’t have that job any more.";
        // "The same, but for Friday" goes where the other day was.
        if(JobOtherValue(job,want) is {} other){
            if(other.Runs==null)return other.Say;
            return await JobAll(q,job,other.Runs,token);
        }
        var (part,at,why)=JobSlots.Changing(job,want.File);
        if(part is JobVaries.None or JobVaries.Several)return why;
        var runs=new List<ShownRun>();
        if(part is JobVaries.File or JobVaries.Path){
            ExplorerView[] views;
            try{views=await DirectTurns.Sta(explorer.Views).WaitAsync(TimeSpan.FromSeconds(15),token);}
            catch(InvalidOperationException ex) when(ex.GetType()==typeof(InvalidOperationException)){return ex.Message;}
            catch(Exception ex) when(ex is TimeoutException or COMException or InvalidCastException or UnauthorizedAccessException){return "Windows didn’t let me look at File Explorer. I did nothing.";}
            var (paths,unclear)=JobFileWork.Pick(want,views,previous,part==JobVaries.Path?"":job.Steps.First(s=>s.File?.Item==at).File!.At);
            if(paths.Length==0)return plain?"“"+job.Name+"” needs a file. Select it in File Explorer and say “do my "+job.Name+" job” again.":unclear;
            if(plain && paths.Length>1)return $"{paths.Length} files are selected. Say “do my {job.Name} job for these {paths.Length}”, or select only one.";
            // "This other file", while the last one is still selected.
            if(want.Other && jobLastFiles.Length>0 && paths.Any(p=>jobLastFiles.Contains(p,StringComparer.OrdinalIgnoreCase)))
                return JobFileWork.Name(paths.First(p=>jobLastFiles.Contains(p,StringComparer.OrdinalIgnoreCase)))+" is the file I just did. Select the other one in File Explorer, then ask again.";
            if(part==JobVaries.Path && paths.Any(p=>!File.Exists(p) || !JobRules.Typeable(p)))return "I can only open a file there, not a folder.";
            foreach(string path in paths)runs.Add(part==JobVaries.Path?new(JobSlots.WithPath(job,at,path),null,JobFileWork.Name(path)){Opens=path}:new(job,[path],JobFileWork.Name(path)));
        }else if(want.Names.Length==0){
            // "For another customer" says that it is somebody else, not who.
            if(part!=JobVaries.Text)return "Which one? Say its name, such as “do the same for …”.";
            runs.Add(new(JobSlots.With(job,at,null)));
        }else{
            if(want.Unclear)return $"I’m not sure if “{want.Names[0]} and {want.Names[1]}” is one or two. Say them one at a time.";
            if(want.Names.Length>JobFileWork.Most)return $"I do up to {JobFileWork.Most} at a time.";
            if(want.Names.Any(n=>!JobRules.Typeable(n)))return "I can’t use that name.";
            foreach(string name in want.Names)runs.Add(new(JobSlots.With(job,at,name),null,"“"+name+"”"));
        }
        return await JobAll(q,job,runs,token);
    }
    async Task<string> JobAll(string q,ShownJob job,List<ShownRun> runs,CancellationToken token){
        for(int i=0;i<runs.Count;i++){runs[i].Number=i+1;runs[i].Total=runs.Count;if(i>0)runs[i-1].Then=runs[i];}
        if(Navigate.IsChecked!=true)await Review(q,"Do “"+job.Name+"”"+(runs[0].Item.Length==0?"":" for "+string.Join(", ",runs.Select(r=>r.Item)))+"?\n"+JobRules.List(runs[0].Job),"Do it",token);
        return await JobPlay(q,runs[0],token);
    }
    const string JobGone="That job was deleted, so I won’t go on with it.";
    static string JobSteps(int n)=>n==1?"1 step":n+" steps";

    // --- Watching
    // Only one step is shown again, and takes the place of this one.
    (ShownJob Job,int At)? jobPatch;
    string JobStart(string name,(ShownJob Job,int At)? patch=null){
        jobWaiting=null;DropDraftJob();jobName=name;jobStarted=Now;jobPatch=patch;
        JobSign? sign=null;
        try{
            // The sign comes first. Without it nothing is watched.
            sign=new(()=>JobFinished(true),()=>{ForgetJobs();Caption("I stopped watching. Nothing was saved.");},()=>jobWatch?.Away(jobWatch.State!="Not looking"));
            sign.Show();
            jobWatch=JobWatch.Make(()=>Dispatcher.BeginInvoke(JobSignText));
        }catch(Exception ex) when(ex is InvalidOperationException or System.ComponentModel.Win32Exception){sign?.Close();return ex.Message;}
        jobSign=sign;
        // The sign says it all and has the buttons. The bar would only cover what the person wants to press.
        if(!Live && IsVisible){jobHid=true;hidden=DateTime.UtcNow;Hide();}
        jobClock??=new(){Interval=TimeSpan.FromMilliseconds(500)};
        jobClock.Tick-=JobTick;jobClock.Tick+=JobTick;jobClock.Start();
        JobSignText();
        if(patch is {} one)return $"I’m watching. Do only step {one.At+1}, then say “done”.\n\nNow it is: {JobRules.Say(one.Job.Steps[one.At])}.";
        // Only the first sentence is spoken. Words in it can't be told apart from an answer for a moment.
        return "I’m watching. Say “done” at the end.\n\nI skip passwords, payments and private windows. For anything else that’s private, say “look away” or press the button on the sign.";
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
    // While another app plays sound, another voice may only make it stop looking.
    string JobWatching(string q,bool click){
        var said=JobPhrases.Watching(q);
        if(click && said is JobAsk.Done or JobAsk.Resume && jobSign!=null)return "Another app is playing sound. Please use the button on the sign.";
        switch(said){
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
        if(jobHid){jobHid=false;try{ShowBar();}catch(InvalidOperationException){}} // It may be closing.
        var sign=jobSign;jobSign=null;sign?.Close();
        return draft;
    }
    string JobDone(string before){
        if(EndWatching() is not {} draft)return "I wasn’t watching.";
        string missed=draft.LeftOut==0?"":draft.LeftOut==1?" One click wasn’t on anything I could name, so it isn’t in the job.":$" {draft.LeftOut} clicks weren’t on anything I could name, so they aren’t in the job.";
        if(jobPatch is {} patch){jobPatch=null;return before+JobPatched(patch,draft,missed);}
        if(JobSlots.Files(new(Guid.Empty,"",default,draft.Steps)).Length>1)
            return before+"You used different files for different steps, and I can repeat a job for only one file at a time. I saved nothing. Show me again with one file."+missed;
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
        DropDraftJob();JobIsLast(job);
        string use=JobUse(job);
        if(draft.Words.Count==0)return "I saved it as “"+job.Name+"”."+note+" "+use;
        Ask(new(null,0,null,false,Job:new(JobQuestion.Keep,draft,Job:job)),120);
        var fields=draft.Words.Keys.Order().Select(i=>JobRules.Field(job.Steps[i])).Distinct().ToArray();
        return $"I saved it as “{job.Name}”.{note} You typed in {string.Join(" and ",fields.Take(3))}{(fields.Length>3?" and more":"")}. Should I keep those words, or ask you each time?\n\n"+
            string.Join("\n",draft.Words.OrderBy(w=>w.Key).Select(w=>JobRules.Field(job.Steps[w.Key])+": “"+w.Value+"”"));
    }
    static string JobUse(ShownJob job)=>JobSlots.Files(job).Length>0?"Select another file and say “do my "+job.Name+" job”, or “do the same for these” for several.":"Say “do my "+job.Name+" job” when you want it.";
    // Stop, Esc, quitting and the settings windows end all of it.
    void ForgetJobs(){
        jobWaiting=null;jobLast=default;routine=routineWaiting=null;jobWake?.Stop();
        if(jobWatch!=null)EndWatching();
        jobPatch=null;DropDraftJob();
    }

    // --- Answers
    async Task<string?> JobReplyTo(string q,JobOpen open,CancellationToken token){
        string cmd=Actions.CommandText(q);
        bool? yes=WindowsControl.YesNo(cmd);
        if(open.Kind==JobQuestion.Mean)return await JobMeanAnswer(q,open,yes,token);
        if(open.Kind==JobQuestion.Mend)return JobMendAnswer(open,yes);
        void Repeat(JobOpen again)=>Ask(new(null,0,null,false,Job:again),120);
        switch(open.Kind){
            case JobQuestion.Name:
                if(open.Heard is {} heard && yes!=null){
                    if(yes==true)return jobs.Find(heard) is {} same?Taken(same):JobSave(heard,open.Draft!,"");
                    Repeat(open with{Heard=null,Again=false});return "What should I call this job then? Or say “don’t save it”.";
                }
                if(JobPhrases.Drops(q) || JobPhrases.Watching(q) is JobAsk.Forget or JobAsk.Pause || yes==false){DropDraftJob();return "Okay. I saved nothing.";}
                string Taken(ShownJob taken){Repeat(open with{Job=taken,Again=false,Heard=null});return "You already have a job called “"+taken.Name+"”. Say “replace it”, or give me another name.";}
                bool replace=open.Job!=null && (yes==true || JobRules.Plain(cmd) is "replace it" or "replace" or "replace that");
                string? name=replace?open.Job!.Name:KnownAction(q) || JobAsked(q) || Regex.IsMatch(cmd,@"(?i)^(?:what|who|when|where|why|how|can|could|would|will|is|are|do|does|did|open|show me|tell me)\b")?null:JobPhrases.Name(q);
                if(name==null){
                    // One more try. After that the words are more likely about something else.
                    if(open.Again)return null;
                    Repeat(open with{Again=true});return "I need a short name first, such as “report”. What should I call this job?";
                }
                if(!replace && jobs.Find(name) is {} other)return Taken(other);
                // Words that were no name would keep a job that nobody wanted to keep. "Call it ..." can only be a name.
                if(!replace && !JobPhrases.PlainName(name) && !Regex.IsMatch(cmd,@"(?i)^(?:please )?(?:call|name) (?:it|this)\b")){Repeat(open with{Heard=name});return "Should I call it “"+name+"”?";}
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
                // "Don't save it" can mean the words or the job.
                if(JobPhrases.Drops(q)){
                    Ask(new(null,0,null,false,Job:new(JobQuestion.Delete,Job:open.Job)),45);
                    return "I won’t keep the words. Delete the job “"+open.Job!.Name+"” too?";
                }
                if(yes==true && !open.Again){Repeat(open with{Again=true});return "Say “keep them” or “ask me”.";}
                return null;
            case JobQuestion.Delete:
                if(yes==null)return null;
                if(yes==false)return "Okay. I kept it.";
                RoutineChanged(open.Job!.Id);
                if(jobWaiting?.Job.Id==open.Job!.Id)jobWaiting=null;
                return jobs.Delete(open.Job.Id)?"I deleted “"+open.Job.Name+"”.":"That job is already gone.";
        }
        var run=open.Run!;
        if(jobs.Find(run.Job.Id)==null){jobWaiting=null;return JobGone;}
        string Ended()=>"Okay. I stopped before step "+(run.At+1)+" of “"+run.Job.Name+"”"+(run.Item.Length>0?" for "+run.Item:"")+"."+(run.Total>1?$" {run.Number-1} of {run.Total} are done.":"");
        switch(open.Why){
            case JobStop.Fill:
                if(open.Heard is {} meant && yes!=null){
                    if(yes==true){run.Fill(meant);break;}
                    Repeat(open with{Heard=null});return "Okay. What should I put in then?";
                }
                if(JobPhrases.SaysLeaveEmpty(q)){run.Skip();break;}
                if(yes==false){jobWaiting=null;return Ended();}
                string words=q.Trim();
                // In quotes it is meant as it is.
                bool exact=SpokenRepair.Unquote(words)!=words;
                if(!exact && JobPhrases.Hesitates(q)){Repeat(open with{Heard=null});return "Take your time. Say or type what I should put in, or “stop”.";}
                // Speech ends a short phrase with a period that nobody said.
                if(words.EndsWith('.') && words.IndexOf('.')==words.Length-1 && words.Split(' ').Length<=6)words=words[..^1];
                if(SpokenRepair.Unquote(words) is {Length:>0} literal)words=literal;
                if(!JobRules.Typeable(words)){Repeat(open with{Heard=null});return "I can type one line of up to "+JobRules.MaxWords+" characters. What should it say?";}
                // A request to Godview is rarely what belongs in a field. In quotes it is.
                if(!exact && (KnownAction(q) || JobAsked(q) || JobPhrases.Orders(q))){
                    Repeat(open with{Heard=words});return "Should I type “"+words+"” there?";
                }
                run.Fill(words);break;
            case JobStop.Approve or JobStop.Replace:
                if(yes==null)return null;
                if(yes==false){jobWaiting=null;return Ended();}
                // Automatic actions may be off by now. Then only the button allows the step.
                if(open.Why==JobStop.Replace)run.Replace();else if(Navigate.IsChecked==true)run.Approve();
                break;
            case JobStop.Back:
                if(yes==null && !JobPhrases.SaysGoOn(q) && !JobPhrases.SaysAgain(q))return null;
                // "No" and "continue" both mean here, not back.
                if(yes==true)run.Back();else run.Stay();
                break;
            default:
                if(yes==false && !JobPhrases.SaysGoOn(q)){jobWaiting=null;return Ended();}
                // The step waits only for the right window, so going on means doing it.
                if(JobPhrases.SaysAgain(q) || open.Why==JobStop.Ready && (JobPhrases.SaysGoOn(q) || yes==true)){run.Again();break;}
                if(!JobPhrases.SaysGoOn(q)){
                    if(yes!=true)return null;
                    Ask(new(null,0,null,false,Job:open),600);return "Say “continue” to go on, or “try again”.";
                }
                if(open.Why==JobStop.Takeover)run.Resume();
                else if(run.Sent)run.GoOn(true);
                else run.Skip();
                break;
        }
        return await JobPlay(q,run,token);
    }

    // --- Repeating
    async Task<string> JobPlay(string q,ShownRun run,CancellationToken token){
        UndoLog.Begin(""); // "Undo that" may not mean the job before this one.
        cancelKey=cancelKey||RegisterHotKey(handle,2,0x4000,27);
        jobWaiting=run;jobWaitingUntil=Now+JobIdleMinutes*60000L;JobIsLast(run.Job);
        interruptedTask=null; // "Continue" means this job now.
        State(2,"Acting");
        var hands=await JobHands.Start(this,previous,TaskCheckpoint,RequireReadyToDispatch,token);
        while(true){
            var reply=await run.Go(hands,(i,step)=>{Flow(0,$"job step {i+1} of {run.Job.Steps.Count}");Caption((run.Total>1?$"{run.Number} of {run.Total} · ":"")+$"Step {i+1} of {run.Job.Steps.Count} · {step}");},token);
            token.ThrowIfCancellationRequested();
            Flow(0,"job "+reply.Why);
            if(reply.Why==JobStop.Finished){
                if(run.Number==1)jobLastFiles=[];
                jobLastFiles=[..jobLastFiles,..run.Opens is {} opened?[opened]:run.Paths];
            }
            if(reply.Why==JobStop.Finished && run.Then is {} next){
                next.Before=[..run.Before,(run.Item,run.Whole)];next.Typed=run.Typed;next.Agreed=run.Agreed;next.Renamed=run.Renamed;
                jobWaiting=run=next;continue;
            }
            if(reply.Why==JobStop.Finished){jobWaiting=null;return (run.Total>1?run.All(reply.Text):reply.Text)+JobLearned(run);}
            // With automatic actions off, a step that asks needs its button, as everywhere else.
            if(reply.Why==JobStop.Approve && Navigate.IsChecked!=true){
                await Review(q,reply.Text,"Allow step",token);
                run.Approve();State(2,"Acting");
                hands=await JobHands.Start(this,previous,TaskCheckpoint,RequireReadyToDispatch,token);
                continue;
            }
            Ask(new(null,0,null,false,Job:new(JobQuestion.Run,Run:run,Why:reply.Why)),reply.Why switch{JobStop.Approve or JobStop.Replace=>45,JobStop.Fill=>120,_=>600});
            WakeJob(run);
            return reply.Text;
        }
    }

    // The person agreed that a control has another name now. The next time it is found at once.
    string JobLearned(ShownRun run){
        if(jobs.Find(run.Job.Id) is not {} saved || run.Learned(saved) is not {} next)return "";
        try{return jobs.Change(saved,next)?" I’ll remember the new name"+(run.Renamed.Count==1?"":"s")+".":"";}
        catch(Exception ex) when(ex is InvalidOperationException || StorageProblem(ex)){return "";}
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
        var all=jobs.List().Where(j=>!RoutineText.Is(j)).ToList();
        if(all.Count==0)return "I don’t know any jobs yet. Say “watch me do this” and show me once.";
        OpenJobs();
        return $"I know {(all.Count==1?"1 job":all.Count+" jobs")}: {string.Join(", ",all.Take(8).Select(j=>"“"+j.Name+"”"))}{(all.Count>8?" and more":"")}.";
    }
    void OpenJobs(Guid select=default){
        if(jobsWindow==null){jobsWindow=new(jobs);jobsWindow.Closed+=(_,_)=>jobsWindow=null;jobsWindow.Show();}
        jobsWindow.Select(select);jobsWindow.Activate();
    }
}
