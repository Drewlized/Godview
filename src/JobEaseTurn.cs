using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

// Dispatcher-owned, like the rest of the taught jobs. The words are read in JobEase.cs.
public partial class Popup{
    // Compared with many short sentences, so the file is read again only after a change.
    (DateTime Changed,IReadOnlyList<ShownJob> All)? jobsRead;
    IReadOnlyList<ShownJob> TaughtJobs(){
        if(!NewParts.Jobs)return [];
        try{
            var changed=System.IO.File.GetLastWriteTimeUtc(System.IO.Path.Combine(Folder,"shown-jobs.bin"));
            if(jobsRead is not {} known || known.Changed!=changed)jobsRead=known=(changed,jobs.List().Where(j=>!RoutineText.Is(j)).ToList());
            return known.All;
        }catch(Exception ex) when(StorageProblem(ex)){return [];}
    }
    JobGuess? JobGuessed(string q)=>NewParts.Jobs && JobCall.Maybe(q) && !KnownAction(q) && Desktop.NamedWindowGoal(q)==null?JobCall.Read(q,TaughtJobs()):null;

    // The step the person wants to change, in the job they name or the one that was just used. Null when it can't be about a job.
    (JobFix Fix,ShownJob? Job)? JobFixed(string q,ShownRun? waits=null){
        if(!NewParts.Jobs || !JobFixes.Maybe(q) || JobFixes.Read(q,waits!=null) is not {} fix)return null;
        if(fix.Job.Length>0){
            string name=JobRules.Plain(JobPhrases.Name(fix.Job)??fix.Job);
            var all=TaughtJobs();
            return all.FirstOrDefault(j=>JobRules.Plain(j.Name)==name) is {} known?(fix,known):all.Count>0?(fix,JobCall.Read("do my "+fix.Job+" job",all) is {Sure:true,Job:{} meant}?meant:null):null;
        }
        if(waits!=null)return jobs.Find(waits.Job.Id) is {} now?(fix,now):null;
        return fix.Step!=0 && jobLast!=default && Now<=jobLastUntil && jobs.Find(jobLast) is {} last && !RoutineText.Is(last)?(fix,last):null;
    }

    // Null when the words are about something else.
    string? JobMended(string q,ShownRun? waits){
        if(JobFixed(q,waits) is not {} found)return null;
        var fix=found.Fix;
        if(found.Job is not {} job)return "I don’t know a job called “"+fix.Job+"”.";
        // A repeat with another value in it counts its steps the same way.
        bool here=waits!=null && waits.Job.Id==job.Id;
        int at=fix.Step==0?waits?.At??-1:fix.Step<0?job.Steps.Count-1:fix.Step-1;
        if(at<0 || at>=job.Steps.Count)return "“"+job.Name+"” has "+JobSteps(job.Steps.Count)+".\n\n"+JobRules.List(job);
        if(fix.How==JobMend.Show){JobIsLast(job);return JobStart("",(job,at));}
        ShownJob next;string question;ShownStep? made=null;
        if(fix.How==JobMend.Remove){
            if(job.Steps.Count==1)return "“"+job.Name+"” has only this step. Say “delete my "+job.Name+" job” to remove all of it.";
            if(JobFixes.Uses(job,at))return JobFixes.Needed(job,at);
            next=job with{Steps=job.Steps.Where((_,i)=>i!=at).ToList()};
            question=$"Remove step {at+1} of “{job.Name}”: {JobRules.Say(job.Steps[at])}?";
        }else{
            var (step,why)=JobFixes.Mend(job,at,fix);
            if(step==null)return why;
            made=step;next=job with{Steps=job.Steps.Select((s,i)=>i==at?step:s).ToList()};
            question=$"Change step {at+1} of “{job.Name}” to: {JobRules.Say(step)}? Now it is: {JobRules.Say(job.Steps[at])}.";
        }
        if(!JobRules.Valid(next))return "I can’t save that change.";
        JobIsLast(job);
        Ask(new(null,0,null,false,Job:new(JobQuestion.Mend,Run:here?waits:null,Job:job){Next=next,Step=at,Made=made}),60);
        return question;
    }
    string? JobMendAnswer(JobOpen open,bool? yes){
        if(yes==null)return null;
        var old=open.Job!;var run=open.Run;
        // The repeat that waited is still there, also after a "no".
        string Wait(string said){
            if(run==null || jobWaiting!=run)return said;
            Ask(new(null,0,null,false,Job:new(JobQuestion.Run,Run:run,Why:JobStop.Ready)),600);
            return said+" Say “continue” to go on with this step, or “stop”.";
        }
        if(yes==false)return Wait("Okay. “"+old.Name+"” stays as it was.");
        if(!jobs.Change(old,open.Next!))return "“"+old.Name+"” was changed somewhere else, so I left it.";
        JobIsLast(open.Next!);
        string done=open.Made==null?$"I removed it. “{old.Name}” has {JobSteps(open.Next!.Steps.Count)} now.":$"Step {open.Step+1} is now: {JobRules.Say(open.Made)}.";
        if(run!=null && open.Made is {} step && run.Put(open.Step,step))return Wait(done);
        // The steps are counted differently now, so the old repeat can't go on.
        if(jobWaiting?.Job.Id==old.Id){jobWaiting=null;if(run!=null)done+=" Say “do my "+old.Name+" job” to start it again.";}
        return done;
    }
    // "Done", after only one step was shown again.
    string JobPatched((ShownJob Job,int At) patch,JobRecorder.Draft draft,string missed){
        var (next,count,why)=JobFixes.Swap(patch.Job,patch.At,draft.Steps);
        if(next==null)return why+missed;
        var shown=next.Steps.Skip(patch.At).Take(count).ToList();
        Ask(new(null,0,null,false,Job:new(JobQuestion.Mend,Job:patch.Job){Next=next,Step=patch.At,Made=count==1?shown[0]:null,Many=count}),120);
        return $"Put {(count==1?"this":"these "+count+" steps")} in place of step {patch.At+1} of “{patch.Job.Name}”: {string.Join(", then ",shown.Take(3).Select(JobRules.Say))}{(count>3?" and more":"")}?{missed} Now it is: {JobRules.Say(patch.Job.Steps[patch.At])}.";
    }

    // "Can you handle the weekly numbers". A yes is remembered, so the same words start it the next time.
    async Task<string> JobMeant(string q,JobGuess guess,CancellationToken token){
        if(guess.Job==null)return "Which job do you mean: "+string.Join(" or ",guess.Several.Select(j=>"“"+j.Name+"”"))+"? Say “do my … job”.";
        if(guess.Sure)return await JobRun(q,guess.Job,token);
        Ask(new(null,0,null,false,Job:new(JobQuestion.Mean,Job:guess.Job,Heard:guess.Said)),45);
        return "Do you mean the job “"+guess.Job.Name+"”?";
    }
    async Task<string?> JobMeanAnswer(string q,JobOpen open,bool? yes,CancellationToken token){
        if(yes==null)return null;
        if(yes==false)return "Okay. I did nothing.";
        if(open.Run is {} run)return await JobPlay(q,run,token);
        if(jobs.Find(open.Job!.Id) is not {} job)return "I don’t have that job any more.";
        if(JobCall.Learn(job,open.Heard??"",jobs.List().Select(j=>j.Name)) is {} next){
            try{if(jobs.Change(job,next))job=next;}
            catch(InvalidOperationException){} // Only a shortcut. The job itself still runs.
        }
        return await JobRun(q,job,token);
    }
    // Null: go on the way it was. Otherwise the repeats with the other value in them, or what to say.
    (List<ShownRun>? Runs,string Say)? JobOtherValue(ShownJob job,JobWant want){
        if(want.File || want.Selected || want.Names.Length==0)return null;
        var fits=want.Names.Select(n=>JobValue.Fit(job,n,DateTime.Now)).ToList();
        if(fits.All(f=>f.Job==null && f.Why.Length==0))return null;
        if(fits.FirstOrDefault(f=>f.Why.Length>0) is {} no)return (null,no.Why);
        if(fits.Any(f=>f.Job==null))return (null,"I can’t tell where “"+want.Names[fits.FindIndex(f=>f.Job==null)]+"” goes in “"+job.Name+"”. Say them one at a time.");
        if(fits.Count>JobFileWork.Most)return (null,$"I do up to {JobFileWork.Most} at a time.");
        var runs=fits.Select((f,i)=>new ShownRun(f.Job!,null,"“"+want.Names[i].Trim('"','“','”')+"”")).ToList();
        if(fits.FirstOrDefault(f=>f.Ask.Length>0) is not {} asks)return (runs,"");
        if(runs.Count>1)return (null,"I can’t tell where “"+want.Names[0]+"” goes in “"+job.Name+"”. Say them one at a time.");
        Ask(new(null,0,null,false,Job:new(JobQuestion.Mean,Run:runs[0],Job:job)),45);
        return (null,asks.Ask);
    }
}
