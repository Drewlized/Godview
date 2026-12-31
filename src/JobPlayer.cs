using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

internal enum JobWindow{Ready,NotOpen,Several,Behind,Private,Refused,Elsewhere}
// Near: not there, but one control has nearly the same name.
internal enum JobSight{One,None,Many,Off,Near}
// Elsewhere: the group it is in now, when that is not the one that was shown.
// Open: whether what it opens is open now. Box: the title of the small window it is in, when that is another one than was shown.
// Handle belongs to the world that found it, and is good only until the next look.
internal sealed record JobFound(JobSight Sight,string Label="",bool? On=null,string? Text=null,object? Handle=null,string? Elsewhere=null,bool? Open=null,string? Box=null);

// The player's only way to reach the computer. Every call that acts repeats the app's own checks.
internal interface IJobWorld{
    // Waits while the task is paused or a possible "stop" is being checked. Throws when it was stopped,
    // and InputTakeoverException when the person used the mouse or keyboard.
    Task Hold(CancellationToken token);
    // Brings the step's app, and for a page its address, to the front. Never picks between two windows.
    Task<JobWindow> Bring(ShownStep step,CancellationToken token);
    Task<JobFound> Find(ShownStep step,CancellationToken token);
    // The title of a small window that came up and is in front of the one the step belongs to, or null.
    Task<string?> InTheWay(ShownStep step,CancellationToken token)=>Task.FromResult<string?>(null);
    // True when the small window that a key was shown in isn't there.
    Task<bool> Lost(ShownStep step,CancellationToken token)=>Task.FromResult(false);
    // The app's present rule for controls that need a question.
    bool Asks(ShownStep step,string label);
    // True once input was sent, also when the call throws afterwards.
    bool Sent{get;}
    Task Act(ShownStep step,JobFound found,string? words,CancellationToken token);
    // Where a question is asked about: the window, its title, the page, the control and what is chosen. Kept only in memory.
    Task<string> Here(JobFound? found,CancellationToken token)=>Task.FromResult("");
    // What the last look at the window saw, as a number. "" when that isn't known.
    string Sight=>"";
    // The page or chat in front, in the same form as in the step.
    string Mark(ShownStep step,JobFound? found)=>step.Mark;
    // An open menu is closed without choosing anything.
    Task Close(CancellationToken token)=>Task.CompletedTask;
    // Changes whenever anything is copied. Never what was copied.
    uint Clip{get;}
    // One step with one file. Why is null when it worked and was seen afterwards. Path is where the file is now.
    Task<(string? Why,string Path)> File(FileStep step,string path,string? name,CancellationToken token);
    // The same file after the person renamed or moved it, or null.
    string? FileId(string path);
    string? FileNow(string id);
    Task Wait(int ms,CancellationToken token);
}

// Ready: the person only has to bring up the right window. The step itself is still to be done.
// Back: the page seems to have started again, and the person is asked whether to go on from an earlier step.
internal enum JobStop{Finished,Fill,Approve,Replace,Yours,Stuck,Takeover,Ready,Back}
internal sealed record JobReply(JobStop Why,string Text);

// One repeat of one job. It lives only in memory, stops at each question, and goes on from the
// same step afterwards. It never sends a step again unless the person says "try again".
// Files and Item: what this repeat is for. Item is shown to the person, such as the name of the file.
internal sealed partial class ShownRun(ShownJob job,string[]? files=null,string item=""){
    internal const int FindMs=8000,LookMs=250,CheckMs=2000,PageMs=2500,AgainMs=1000,SlowMs=20000,NearMs=4000,BoxMs=5000;
    readonly HashSet<int> skipped=new(),unsure=new();
    bool sent;
    uint? copied;
    // A yes counts for one step, in the window, page and control that the question was about.
    (string What,string Here)? approved,asked;
    string? words;
    // The press before, when what it does to the page has not been seen yet.
    (ShownStep Step,string Sight)? pressed;
    int turn;
    bool replace;
    // What was typed in a field, for the later steps that depend on it.
    readonly Dictionary<string,string> values=new(StringComparer.Ordinal);
    readonly string[] files=files?.ToArray()??[];
    readonly string?[] ids=new string?[files?.Length??0];
    internal string Item=>item;
    // The file that is opened in this repeat, when the app's own box asks for it.
    internal string? Opens{get;init;}
    // The same job for the next one. A stop, a "no" or a question that nobody answers ends all of them.
    internal ShownRun? Then{get;set;}
    internal HashSet<(string Field,string Text)> Typed{get;set;}=new();
    // Other pages than the shown one that the person agreed to, for this request.
    internal HashSet<string> Agreed{get;set;}=new();
    // Controls that have another name now, as the person agreed. The key is the app, the role and the name that was shown.
    internal Dictionary<string,string> Renamed{get;set;}=new(StringComparer.Ordinal);
    static string Key(string app,string role,string name)=>app+"\n"+role+"\n"+name;
    // The job with those names in it, to save it. Null when nothing changed.
    internal ShownJob? Learned(ShownJob saved){
        if(Renamed.Count==0)return null;
        var next=saved with{Steps=saved.Steps.Select(Now).ToList()};
        return next.Steps.SequenceEqual(saved.Steps)?null:next;
    }
    ShownStep Now(ShownStep s)=>s.Do==JobDo.Key?Renamed.TryGetValue(Key(s.App,s.Role,s.Place),out var place)?s with{Place=place}:s:
        s.Do is JobDo.Press or JobDo.Set or JobDo.Fill && Renamed.TryGetValue(Key(s.App,s.Role,s.Name),out var name)?s with{Name=name,Id=""}:s;
    internal int Number{get;set;}=1;internal int Total{get;set;}=1;
    internal ShownJob Job=>job;
    // The person changed a step while this repeat waits. That step is done anew, everything before it stays done.
    internal bool Put(int at,ShownStep step){
        if(at<0 || at>=job.Steps.Count)return false;
        job=job with{Steps=job.Steps.Select((s,i)=>i==at?step:s).ToList()};
        given.Remove(at);
        if(at==At){Again();Reset();}
        return true;
    }
    // Where the files are now. Kept only in memory.
    internal IReadOnlyList<string> Paths=>files;
    internal int At{get;private set;}
    internal void Approve(){approved=asked;}
    internal void Replace(){replace=true;}
    internal void Fill(string text){words=text;}
    internal void Skip(){int to=Math.Max(ahead,At+1);while(At<to){skipped.Add(At);Next();}}
    // Input went out in this step, so it may have happened. Going on must not repeat it.
    internal bool Sent=>sent;
    internal void GoOn(bool looked){if(!sent)return;if(!looked)unsure.Add(At);Next();}
    internal void Again(){sent=false;approved=null;pressed=null;}
    void Next(){At++;approved=asked=used=null;words=null;replace=sent=false;ahead=tries=0;stay=false;}
    // After other work, nothing that was approved before still counts.
    internal void Reset(){approved=asked=null;words=null;replace=false;}

    string Where=>(Total>1?$"{Number} of {Total}, {item}. ":"")+$"Step {At+1} of {job.Steps.Count}: ";
    static string Field(ShownStep s)=>JobRules.Field(s);
    JobReply Stuck(string why)=>new(JobStop.Stuck,Where+why+" Do that step yourself and say “continue”, or say “try again”.");

    internal async Task<JobReply> Go(IJobWorld world,Action<int,string> show,CancellationToken token){
        int mine=++turn;
        // Everything can have changed while it waited.
        look=mine>1;ahead=tries=0;used=null;Blocked=false;
        try{return await Go(world,show,mine,token);}
        // Whatever ended it, a yes that wasn't used is over.
        finally{if(turn==mine){approved=used=null;replace=false;}}
    }
    async Task<JobReply> Go(IJobWorld world,Action<int,string> show,int mine,CancellationToken token){
        while(At<job.Steps.Count){
            token.ThrowIfCancellationRequested();
            var step=job.Steps[At];int at=At;
            show(At,JobRules.Say(step));
            JobReply? stop;
            try{stop=await One(world,step,token);}
            catch(InputTakeoverException){
                return sent?new(JobStop.Takeover,Where+"you took over, so I stopped. I may already have done “"+JobRules.Say(step)+"”. Say “continue” to go on after it.")
                    :new(JobStop.Takeover,Where+"you took over, so I stopped. Say “continue” when you’re ready.");
            }
            // The window moved, changed or was covered at the last moment. Nothing went out, so the same step is looked for again.
            catch(InvalidOperationException) when(!sent && step.Do!=JobDo.File && tries<MostTries && turn==mine && At==at){
                tries++;approved=used;used=null;
                try{await world.Wait(tries*2*LookMs,token);}
                catch(InputTakeoverException){return new(JobStop.Takeover,Where+"you took over, so I stopped. Say “continue” when you’re ready.");}
                continue;
            }
            catch(InvalidOperationException ex){
                // Something went out and the result is unknown. It is not sent again by itself.
                stop=sent?new(JobStop.Stuck,Where+"I’m not sure that “"+JobRules.Say(step)+"” worked. Check it. Say “continue” if it did, or “try again”."):Stuck(ex.Message);
            }
            // The person went on in a new request while the last press was still under way.
            if(turn!=mine || At!=at)throw new OperationCanceledException();
            if(stop!=null)return stop;
            Next();tries=0;
        }
        return new(JobStop.Finished,Ending()+await Left(world,token));
    }

    // The job is over, but its last press can have made the app ask something.
    async Task<string> Left(IJobWorld world,CancellationToken token){
        var last=job.Steps[^1];
        if(last.Box!=JobRules.Main || last.Do is not (JobDo.Press or JobDo.Open or JobDo.Key) || skipped.Contains(job.Steps.Count-1))return "";
        try{
            await world.Wait(2*LookMs,token);
            return await world.InTheWay(last,token) is {} box?$" {last.AppName} now shows "+(box.Trim().Length==0?"a box":"the box “"+box+"”")+", and I left it for you.":"";
        }catch(Exception ex) when(ex is InputTakeoverException or InvalidOperationException){return "";}
    }
    async Task<JobReply?> One(IJobWorld world,ShownStep step,CancellationToken token){
        await world.Hold(token);
        bool follows=false;step=Now(step);
        if(step.Do==JobDo.File)return await Files(world,step.File!,token);
        if(step.Do!=JobDo.Yours && step.Do!=JobDo.Go && JobSlots.Uses(step.Name) && job.Steps.Take(At).Any(s=>s.Slot.Length>0)){
            if(JobSlots.Put(step.Name,values) is not {} name)return Stuck("it depends on words that weren’t given.");
            step=step with{Name=name};follows=true;
        }
        if(step.Do==JobDo.Yours)return new(JobStop.Yours,Where+(step.Name.Length>0?"please "+step.Name+". Then say “continue”.":"this part is private, so I didn’t learn it. Do it yourself, then say “continue”."));
        switch(await world.Bring(step,token)){
            case JobWindow.NotOpen:return Stuck("I couldn’t open "+step.AppName+".");
            case JobWindow.Several:return new(JobStop.Ready,Where+step.AppName+" has more than one window. Click the one to use, then say “continue”.");
            case JobWindow.Behind:return Wait(Where+"Windows keeps another app in front. Click "+step.AppName+" once, and I’ll go on. Or say “continue”.");
            case JobWindow.Private:return new(JobStop.Yours,Where+"this window is private, so I don’t work in it. Do that step yourself, then say “continue”.");
            case JobWindow.Refused:return Stuck("I can’t work in "+step.AppName+".");
            // Opening it once more would only add another tab.
            case JobWindow.Elsewhere when step.Do==JobDo.Go:return new(JobStop.Stuck,Where+"I couldn’t get to "+JobRules.Host(step.Site)+". The page may still be loading. When it is there, say “continue”, or say “try again”.");
            case JobWindow.Elsewhere:return Wait(Where+"I couldn’t get to "+JobRules.Host(step.Site)+". The page may still be loading. When it is there, I’ll go on. Or say “continue”.");
        }
        if(step.Do is JobDo.Show or JobDo.Go)return null;
        if(look && !stay && await Emptied(world,step,token) is {} back)return back;
        look=false;
        if(step.Do==JobDo.Key)return await Key(world,step,token);
        if(step.Do==JobDo.Fill)return await FillIn(world,step,token);

        var found=await Look(world,step,token);
        // A name made from the words of this repeat, such as "Show Smith", is that one or nothing.
        if(follows && found.Sight==JobSight.Near)found=new(JobSight.None);
        if(found.Sight is not (JobSight.One or JobSight.Near))return await Gone(world,step,found,token);
        if(Same is {} stays)return stays;
        // Pressing it again would close what the press was there to open.
        if(step.Do==JobDo.Press && step.Role!="MenuItem" && step.On==true && found.Open==true && found.Sight==JobSight.One)return null;
        // A menu item without a tick doesn't say that it could have one.
        bool menu=step.Role=="MenuItem",right=step.Do==JobDo.Set && (menu?found.On==true:found.On)==step.On || menu && step.Do==JobDo.Press && found.On==true;
        if(right){if(menu)await world.Close(token);return null;} // Already as it was left.
        if(JobRules.Pays(found.Label))return new(JobStop.Yours,Where+"I never pay. Press “"+found.Label+"” yourself if you want it, then say “continue”.");
        bool near=found.Sight==JobSight.Near;
        string what=JobRules.Say(step with{Name=found.Label})+Moved(step,found)+Other(world,step,found);
        if((near || found.Elsewhere!=null || found.Box!=null || world.Asks(step,found.Label)) && await Ask(world,found,what,token,near?"I can’t find "+Field(step)+". "+what+" instead":null) is {} ask)return ask;
        if(near)step=Rename(step,found);
        string sight=world.Sight;
        await Do(world,step,found,null,token);
        if(sight.Length>0 && step.Do is JobDo.Press or JobDo.Open)pressed=(step,sight);
        if(step.Do==JobDo.Set && !menu && !await Until(world,step,f=>f.On==step.On,token))
            return new(JobStop.Stuck,Where+"I pressed “"+found.Label+"”, but I can’t see that it is "+(step.On==true?"on":"off")+". Check it, then say “continue”.");
        return null;
    }
    // The same name in another part of the window can be about something else.
    static string Moved(ShownStep step,JobFound found)=>found.Box!=null?" in "+(found.Box.Trim().Length==0?"a box without a name":"the box “"+found.Box+"”")+", not in the one you showed me":found.Elsewhere==null?"":
        " in "+(found.Elsewhere.Trim().Length==0?"another part of the window":JobRules.IsHidden(found.Elsewhere)?"another row or group":"“"+found.Elsewhere+"”")+", not in "+(step.Do==JobDo.Key || JobRules.IsHidden(step.Place)?"the one you showed me":"“"+step.Place+"”");
    // The same button on the page of another order, or in another chat.
    string Other(IJobWorld world,ShownStep step,JobFound? found){
        if(step.Mark.Length==0)return "";
        string now=world.Mark(step,found);
        return now==step.Mark || Agreed.Contains(now)?"":step.Site.Length>0?", on another page than the one you showed me":", in another chat than the one you showed me";
    }
    // Null when this exact action was just approved.
    async Task<JobReply?> Ask(IJobWorld world,JobFound? found,string what,CancellationToken token,string? said=null,bool file=false){
        // A question about one file names that file. The window doesn't matter to it.
        string here=file?"":await world.Here(found,token);
        if(approved==(what,here)){used=approved;approved=null;agreed.Add(At);return null;}
        // A page that is still loading gets its title a moment later. A question about it as it was before could never be answered.
        for(int spent=0,same=0;!file && same<2 && spent<3000;spent+=LookMs){
            await world.Hold(token);await world.Wait(LookMs,token);
            string now=await world.Here(found,token);
            same=now==here?same+1:0;here=now;
        }
        bool other=approved is {} before && before.What==what;
        asked=(what,here);approved=null;
        return new(JobStop.Approve,Where+(other?"something changed there, so I ask again. ":"")+(tried.Contains(At)?"I may have done this already. "+(said??what)+" once more?":(said??what)+"?"));
    }
    ShownStep Rename(ShownStep step,JobFound found){
        var shown=job.Steps[At];
        string name=found.Label.Trim();
        // A name that is content, such as a long one, counts only for now.
        if(name.Length is >0 and <=300 && !JobRules.Content(step.Role,name,step.App,step.Site))Renamed[Key(shown.App,shown.Role,shown.Do==JobDo.Key?shown.Place:shown.Name)]=JobRules.Partner(name);
        return step with{Name=found.Label,Id=""};
    }
    // Why a control isn't there, in one line: a box in between, or a step that was done already.
    async Task<JobReply> Gone(IJobWorld world,ShownStep step,JobFound found,CancellationToken token){
        if(found.Sight!=JobSight.None)return Missing(step,found);
        if(await world.InTheWay(step,token) is {} box)return InTheWay(world,box);
        return await Around(world,step,token)??Missing(step,found);
    }
    // "Are you sure?" after deleting belongs to the step before. The person may say no there, so then they say how it goes on.
    JobReply InTheWay(IJobWorld world,string box){
        string text=Where+(box.Trim().Length==0?"a box":"the box “"+box+"”")+" is in the way. Answer it yourself, ";
        return At>0 && Lasts(world,At-1)?new(JobStop.Ready,text+"then say “continue”."):Wait(text+"and I’ll go on. Or say “continue”.");
    }
    JobReply Missing(ShownStep step,JobFound found)=>found.Sight switch{
        JobSight.Many=>Stuck("I see more than one "+Field(step)+" in "+step.AppName+"."),
        JobSight.Off=>Stuck(Field(step)+" is turned off in "+step.AppName+"."),
        _=>Stuck("I can’t find "+Field(step)+" in "+step.AppName+".")};

    // The next control is often still loading. Waiting for it also checks the step before.
    // On a slow page the old one is still there for a while, with the same buttons.
    JobReply? Same;
    async Task<JobFound> Look(IJobWorld world,ShownStep step,CancellationToken token){
        JobFound found=new(JobSight.None);Same=null;
        var before=pressed;
        bool again=before is {} p && p.Step.Name==step.Name && p.Step.Role==step.Role,
            web=before is {} w && w.Step.Site.Length>0 && step.Site.Length>0,
            leads=web && before!.Value.Step.Mark.Length>0 && step.Mark.Length>0 && before.Value.Step.Mark!=step.Mark;
        int patience=before==null?0:web?leads?SlowMs:again?FindMs:PageMs:again?AgainMs:0;
        // How long the window has looked the same, and which box has been in front of it.
        int still=0,boxed=0;string last="";
        for(int spent=0;;spent+=LookMs){
            await world.Hold(token);
            found=await world.Find(step,token);
            if(world.Sight!=last){last=world.Sight;still=0;}else if(spent>0)still+=LookMs;
            bool old=before is {} b && patience>0 && world.Sight==b.Sight;
            // After a yes for this very control there is nothing left to wait for.
            bool near=found.Sight==JobSight.Near && (approved!=null || !old && spent>=NearMs && still>=LookMs);
            if((found.Sight==JobSight.One || near) && (!old || spent>=patience)){
                if(old && web && (again || leads))Same=new(JobStop.Stuck,Where+"I pressed “"+before!.Value.Step.Name+"”, but the page didn’t change. It may still be loading. Check it. Say “try again” to go on here, or do this step yourself and say “continue”.");
                else pressed=null;
                return found;
            }
            // A small window that asks something won't go away by itself.
            if(found.Sight==JobSight.None && await world.InTheWay(step,token)!=null){boxed+=LookMs;if(boxed>=BoxMs)return found;}else boxed=0;
            // A page that is still the old one, or still changing, gets more time.
            if(spent>=(web && (old || still<FindMs)?SlowMs:FindMs))return found;
            await world.Wait(LookMs,token);
        }
    }
    static async Task<bool> Until(IJobWorld world,ShownStep step,Func<JobFound,bool> ok,CancellationToken token){
        for(int spent=0;;spent+=LookMs){
            await world.Hold(token);
            if(await world.Find(step,token) is {Sight:JobSight.One} now && ok(now))return true;
            if(spent>=CheckMs)return false;
            await world.Wait(LookMs,token);
        }
    }
    async Task Do(IJobWorld world,ShownStep step,JobFound found,string? text,CancellationToken token){
        await world.Hold(token);
        // From here on it may have happened. A new request can come in while the app is still answering.
        int mine=turn,at=At;bool was=sent;
        sent=true;
        try{await world.Act(step,found,text,token);}
        finally{if(turn==mine && At==at){sent=was | world.Sent;if(sent)tried.Add(At);}}
    }

    static ShownStep Into(ShownStep key)=>key with{Do=JobDo.Fill,Name=key.Place,Place=""};
    async Task<JobReply?> Key(IJobWorld world,ShownStep step,CancellationToken token){
        // Enter in a search field looks something up. Anywhere else it can send or accept.
        bool search=step.Name=="Enter" && JobRules.SearchField(step.Place);
        // Copied text from outside this job can be anything, also a password.
        bool ask=step.Name switch{"Enter"=>!search,"Ctrl+V"=>copied==null || copied!=world.Clip,"Ctrl+S" or "Ctrl+P" or "Ctrl+X"=>true,_=>false};
        JobFound found=new(JobSight.None);
        if(step.Role.Length>0){
            found=await Look(world,Into(step),token);
            if(found.Sight is not (JobSight.One or JobSight.Near))return await Gone(world,Into(step),found,token);
            if(Same is {} stays)return stays;
        }else for(int spent=0;;spent+=LookMs){
            // Without a field, the key would go to whatever is in front.
            string? box=await world.InTheWay(step,token);
            if(box==null && !await world.Lost(step,token))break;
            if(spent>=BoxMs)return box!=null?InTheWay(world,box):Stuck("I can’t see the window that you showed me for this.");
            await world.Hold(token);await world.Wait(LookMs,token);
        }
        bool near=found.Sight==JobSight.Near,one=near || found.Sight==JobSight.One;
        string field=near?Field(Into(step)):"";
        if(near){ask=true;step=step with{Place=found.Label};}
        ask|=found.Box!=null;
        string what=JobRules.Say(step)+(found.Box!=null?Moved(step,found):"")+Other(world,step,one?found:null);
        if(ask && await Ask(world,one?found:null,what,token,near?"I can’t find "+field+". "+what+" instead":null) is {} question)return question;
        if(near)Rename(Into(step),found);
        if(step.Name is not ("Ctrl+C" or "Ctrl+X")){await Do(world,step,found,null,token);return null;}
        uint clip=world.Clip;copied=null;
        await Do(world,step,found,null,token);
        // The app copies a moment later, and some do it in parts. Anything copied after that isn't this job's.
        for(int spent=0;spent<1000;spent+=LookMs){
            uint now=world.Clip;
            await world.Hold(token);await world.Wait(LookMs,token);
            if(now!=clip && now==world.Clip){copied=now;break;}
        }
        return null;
    }
    // Renaming and moving are done as Windows does them, without pressing anything, and looked at afterwards.
    async Task<JobReply?> Files(IJobWorld world,FileStep step,CancellationToken token){
        int n=step.Item-1;
        if(n>=files.Length)return Stuck("I don’t know which file you mean.");
        if(ids[n] is {} id && world.FileNow(id) is {} now)files[n]=now;
        string path=files[n];ids[n]??=world.FileId(path);
        string shown="“"+path.TrimEnd('\\','/').Split('\\','/')[^1]+"”";
        string? name=null;
        if(step.How=="rename"){
            name=words??JobSlots.NewName(step,path,values);
            if(name==null)return new(JobStop.Fill,Where+"what should I call "+shown+"?");
        }
        // A question about this very file, every time.
        if(step.How=="recycle" && await Ask(world,null,"Move "+path+" to the Recycle Bin",token,"Move "+shown+" to the Recycle Bin",true) is {} ask)return ask;
        await world.Hold(token);
        string? why;
        try{(why,files[n])=await world.File(step,path,name,token);}
        finally{sent|=world.Sent;}
        if(why==null){ids[n]=step.How=="recycle"?null:world.FileId(files[n]);return null;}
        words=null;sent=false; // It says itself that it wasn't done, so trying again is safe.
        return Stuck(why);
    }
    async Task<JobReply?> FillIn(IJobWorld world,ShownStep step,CancellationToken token){
        string? text=words??step.Words??given.GetValueOrDefault(At);
        if(text!=null && step.Slot.Length>0)values[step.Slot]=text;
        if(text==null)return new(JobStop.Fill,Where+"what should I put in "+Field(step)+"?");
        var found=await Look(world,step,token);
        if(found.Sight is not (JobSight.One or JobSight.Near))return await Gone(world,step,found,token);
        bool near=found.Sight==JobSight.Near;
        if(found.Text==text && !near)return null;
        if(Same is {} stays)return stays;
        string other=Other(world,step,found),what="Type in "+Field(near?step with{Name=found.Label}:step)+Moved(step,found)+other;
        if((near || found.Elsewhere!=null || found.Box!=null || other.Length>0) && await Ask(world,found,what,token,near?"I can’t find "+Field(step)+". "+what+" instead":null) is {} ask)return ask;
        if(near){step=Rename(step,found);if(found.Text==text)return null;}
        // One yes is enough for the other fields of the same page.
        if(other.Length>0)Agreed.Add(world.Mark(step,found));
        // What the box for opening files suggests isn't the person's either.
        // What the one before in this same request left there was typed by Godview itself.
        if(found.Text is {Length:>0} && !replace && (Opens==null || text!=Opens) && !Typed.Contains((Field(step),found.Text)) &&
            // It was stopped in the middle of typing these very words.
            !(tried.Contains(At) && text.StartsWith(found.Text,StringComparison.Ordinal)))return new(JobStop.Replace,Where+Field(step)+" already has words in it. Should I replace them?");
        given[At]=text;
        await Do(world,step,found,text,token);
        Typed.Add((Field(step),text));
        if(await Until(world,step,f=>f.Text==text,token))return null;
        return new(JobStop.Stuck,Where+"I typed in "+Field(step)+", but I can’t see the words there. Check it, then say “continue”.");
    }

    string For=>item.Length==0?"":" for "+item;
    // Skipped or not confirmed steps are never lost among several.
    internal bool Whole=>skipped.Count==0 && unsure.Count==0;
    // The ones of the same request that are finished, and whether every step of them was done and seen.
    internal (string Item,bool Whole)[] Before{get;set;}=[];
    internal string All(string last){
        var every=Before.Append((Item:item,Whole)).ToArray();
        int open=every.Count(e=>!e.Whole),check=last.IndexOf(" The last step was “",StringComparison.Ordinal);
        return $"I did “{job.Name}” for {(open==0?"all ":"")}{every.Length}: {string.Join(", ",every.Take(6).Select(e=>e.Item))}{(every.Length>6?$" and {every.Length-6} more":"")}."+
            (open>0?$" In {open} of them you did a step or I couldn’t confirm one.":"")+(check>=0?last[check..]:"");
    }
    string Ending(){
        int total=job.Steps.Count;
        int yours=skipped.Count,mine=total-yours-unsure.Count;
        var last=job.Steps[^1];
        string text=mine==total?$"I did {(total==1?"the one step":"all "+total+" steps")} of “{job.Name}”{For}.":
            $"That was “{job.Name}”{For}. I did {mine} of {total} steps"+(yours>0?$", and {yours} {(yours==1?"was":"were")} yours":"")+(unsure.Count>0?$". I couldn’t confirm {unsure.Count}":"")+".";
        // Only these were looked at afterwards. For a press nothing says what the app did with it.
        if(!skipped.Contains(total-1) && !unsure.Contains(total-1) && last.Do is not (JobDo.Set or JobDo.Fill or JobDo.Show or JobDo.Go or JobDo.Yours or JobDo.File))
            text+=" The last step was “"+JobRules.Say(last)+"”. Check that it did what you wanted.";
        return text;
    }
}
