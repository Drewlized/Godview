using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

// How a repeat goes on after an interruption: a box that came up, a page that was slow or started again,
// a window that moved, or the person who did something in between.
// Going back over steps never crosses one that sends, buys, deletes or can't be taken back.
internal sealed partial class ShownRun{
    internal const int MostTries=3,MostBack=3,MostAhead=5;
    // What was typed in which step, so that it isn't asked again.
    readonly Dictionary<int,string> given=new();
    // Steps whose input went out at least once, and steps that the person said yes to.
    readonly HashSet<int> tried=new(),agreed=new();
    // A yes that was used for an input that never went out.
    (string What,string Here)? used;
    int tries,ahead,back,backs;
    // look: it waited, so the page is looked over first. stay: the person doesn't want to go back.
    bool look,stay;
    // It waits only for a box, a window or a page. When that is gone, it can go on without a word.
    internal bool Blocked{get;private set;}
    internal int Woke{get;set;}
    internal ShownStep Step=>job.Steps[At];
    JobReply Wait(string text){Blocked=true;return new(JobStop.Ready,text);}

    // One of Godview's own checks, which come before the input. Windows can use the same kind of error for a press
    // that the app began and didn't finish, and that one is never pressed again by itself.
    internal static bool Own(Exception error)=>error.GetType()==typeof(InvalidOperationException) && error.Source==typeof(ShownRun).Assembly.GetName().Name;

    // "Continue" after the person took over, or after other work.
    internal void Resume(){
        if(!sent)return;
        // These look first and do only what is missing.
        if(job.Steps[At].Do is JobDo.Fill or JobDo.Set or JobDo.Go or JobDo.Show)Again();else GoOn(false);
    }
    internal void Stay(){stay=true;}
    internal void Back(){
        if(back<0 || back>=At)return;
        for(int i=back;i<At;i++){skipped.Remove(i);unsure.Remove(i);}
        At=back;backs++;Again();Reset();used=null;ahead=tries=0;stay=false;
    }
    // Doing it twice is never harmless.
    bool Lasts(IJobWorld world,int i){
        var s=Now(job.Steps[i]);
        return agreed.Contains(i) || s.Do==JobDo.File || s.Do==JobDo.Key && !(s.Name is "Ctrl+C" or "Ctrl+A" or "Ctrl+F" || s.Name=="Enter" && JobRules.SearchField(s.Place)) ||
            s.Do is JobDo.Press or JobDo.Open or JobDo.Set && (world.Asks(s,s.Name) || JobRules.Pays(s.Name));
    }
    // The first step that may be done once more, seen from here.
    int Earliest(IJobWorld world){int i=At;while(i>0 && !Lasts(world,i-1))i--;return i;}

    // A page that was loaded again has lost what was typed. Pressing "Save" there would save nothing.
    async Task<JobReply?> Emptied(IJobWorld world,ShownStep step,CancellationToken token){
        if(backs>=MostBack)return null;
        int first=-1;string field="";
        for(int i=At-1,seen=0,from=Earliest(world);i>=from && seen<6;i--){
            var s=Now(job.Steps[i]);
            if(s.App!=step.App || s.Site!=step.Site || s.Box!=step.Box)break;
            if(s.Do!=JobDo.Fill || !given.TryGetValue(i,out var text) || text.Length==0)continue;
            seen++;
            await world.Hold(token);
            if(await world.Find(s,token) is {Sight:JobSight.One,Text:""}){first=i;field=Field(s);}
        }
        if(first<0)return null;
        back=first;
        return new(JobStop.Back,Where+field+$" is empty now, so the page may have started again. Should I go back to step {first+1}?");
    }
    // The control isn't there. After a wait the person can have done some steps, or the page can have started again.
    async Task<JobReply?> Around(IJobWorld world,ShownStep step,CancellationToken token){
        async Task<ShownStep?> There(int i){
            var s=Now(job.Steps[i]);
            return s.Do is JobDo.Press or JobDo.Open or JobDo.Set or JobDo.Fill && s.App==step.App && s.Site==step.Site && s.Name.Length>0 && !JobSlots.Uses(s.Name) &&
                (s.Role,s.Name)!=(step.Role,step.Name) && (await world.Find(s,token)).Sight==JobSight.One?s:null;
        }
        int most=turn>1?MostAhead:step.Do is JobDo.Press or JobDo.Open?1:0;
        for(int i=At+1;i<job.Steps.Count && i<=At+most;i++){
            if(await There(i) is not {} next)continue;
            ahead=i;
            return new(JobStop.Stuck,Where+"I can’t find "+Field(step)+", but "+(i==At+1?"the next one, "+Field(next)+", is already there. Say “continue” to go on with that, or “try again”.":
                $"step {i+1}, "+Field(next)+$", is already there. Say “continue” if steps {At+1} to {i} are done, or “try again”."));
        }
        if(turn==1 || stay || backs>=MostBack)return null;
        for(int i=Earliest(world);i<At;i++){
            if(await There(i) is not {} before)continue;
            back=i;
            return new(JobStop.Back,Where+"I can’t find "+Field(step)+$", so the page may have started again. Should I go back to step {i+1}, "+Field(before)+"?");
        }
        return null;
    }
}
