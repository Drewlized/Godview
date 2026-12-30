using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

internal enum JobWindow{Ready,NotOpen,Several,Private,Refused,Elsewhere}
internal enum JobSight{One,None,Many,Off}
// Elsewhere: the group it is in now, when that is not the one that was shown.
// Handle belongs to the world that found it, and is good only until the next look.
internal sealed record JobFound(JobSight Sight,string Label="",bool? On=null,string? Text=null,object? Handle=null,string? Elsewhere=null);

// The player's only way to reach the computer. Every call that acts repeats the app's own checks.
internal interface IJobWorld{
    // Waits while the task is paused or a possible "stop" is being checked. Throws when it was stopped,
    // and InputTakeoverException when the person used the mouse or keyboard.
    Task Hold(CancellationToken token);
    // Brings the step's app, and for a page its address, to the front. Never picks between two windows.
    Task<JobWindow> Bring(JobStep step,CancellationToken token);
    Task<JobFound> Find(JobStep step,CancellationToken token);
    // The app's present rule for controls that need a question.
    bool Asks(JobStep step,string label);
    // True once input was sent, also when the call throws afterwards.
    bool Sent{get;}
    Task Act(JobStep step,JobFound found,string? words,CancellationToken token);
    // Changes whenever anything is copied. Never what was copied.
    uint Clip{get;}
    // One step with one file. Why is null when it worked and was seen afterwards. Path is where the file is now.
    Task<(string? Why,string Path)> File(FileStep step,string path,string? name,CancellationToken token);
    // The same file after the person renamed or moved it, or null.
    string? FileId(string path);
    string? FileNow(string id);
    Task Wait(int ms,CancellationToken token);
}

internal enum JobStop{Finished,Fill,Approve,Replace,Yours,Stuck,Takeover}
internal sealed record JobReply(JobStop Why,string Text);

// One repeat of one job. It lives only in memory, stops at each question, and goes on from the
// same step afterwards. It never sends a step again unless the person says "try again".
// Files and Item: what this repeat is for. Item is shown to the person, such as the name of the file.
internal sealed class ShownRun(ShownJob job,string[]? files=null,string item=""){
    internal const int FindMs=8000,LookMs=250,CheckMs=2000;
    readonly HashSet<int> skipped=new(),unsure=new();
    bool sent;
    uint? copied;
    string? approved,words;
    bool replace;
    // What was typed in a field, for the later steps that depend on it.
    readonly Dictionary<string,string> values=new(StringComparer.Ordinal);
    readonly string[] files=files?.ToArray()??[];
    readonly string?[] ids=new string?[files?.Length??0];
    internal string Item=>item;
    // The same job for the next one. A stop, a "no" or a question that nobody answers ends all of them.
    internal ShownRun? Then{get;set;}
    internal HashSet<(string Field,string Text)> Typed{get;set;}=new();
    internal int Number{get;set;}=1;internal int Total{get;set;}=1;
    internal ShownJob Job=>job;
    internal int At{get;private set;}
    // Set by the answer to the open question. Each one counts for one step and one label.
    internal string? Asked{get;private set;}
    internal void Approve(){approved=Asked;}
    internal void Replace(){replace=true;}
    internal void Fill(string text){words=text;}
    internal void Skip(){skipped.Add(At);Next();}
    // Input went out in this step, so it may have happened. Going on must not repeat it.
    internal bool Sent=>sent;
    internal void GoOn(bool looked){if(!sent)return;if(!looked)unsure.Add(At);Next();}
    internal void Again(){sent=false;approved=null;}
    void Next(){At++;approved=words=Asked=null;replace=sent=false;}
    // After other work, nothing that was approved before still counts.
    internal void Reset(){approved=words=Asked=null;replace=false;}

    string Where=>(Total>1?$"{Number} of {Total}, {item}. ":"")+$"Step {At+1} of {job.Steps.Count}: ";
    static string Field(JobStep s)=>JobRules.Field(s);
    JobReply Stuck(string why)=>new(JobStop.Stuck,Where+why+" Do that step yourself and say “continue”, or say “try again”.");

    internal async Task<JobReply> Go(IJobWorld world,Action<int,string> show,CancellationToken token){
        while(At<job.Steps.Count){
            token.ThrowIfCancellationRequested();
            var step=job.Steps[At];
            show(At,JobRules.Say(step));
            JobReply? stop;
            try{stop=await One(world,step,token);}
            catch(InputTakeoverException){
                return sent?new(JobStop.Takeover,Where+"you took over, so I stopped. I may already have done “"+JobRules.Say(step)+"”. Say “continue” to go on after it.")
                    :new(JobStop.Takeover,Where+"you took over, so I stopped. Say “continue” when you’re ready.");
            }
            catch(InvalidOperationException ex){
                // Something went out and the result is unknown. It is not sent again by itself.
                stop=sent?new(JobStop.Stuck,Where+"I’m not sure that “"+JobRules.Say(step)+"” worked. Check it. Say “continue” if it did, or “try again”."):Stuck(ex.Message);
            }
            if(stop!=null)return stop;
            Next();
        }
        return new(JobStop.Finished,Ending());
    }

    async Task<JobReply?> One(IJobWorld world,JobStep step,CancellationToken token){
        await world.Hold(token);
        if(step.Do==JobDo.File)return await Files(world,step.File!,token);
        if(step.Do!=JobDo.Yours && step.Do!=JobDo.Go && JobSlots.Uses(step.Name) && job.Steps.Take(At).Any(s=>s.Slot.Length>0)){
            if(JobSlots.Put(step.Name,values) is not {} name)return Stuck("it depends on words that weren’t given.");
            step=step with{Name=name};
        }
        if(step.Do==JobDo.Yours)return new(JobStop.Yours,Where+(step.Name.Length>0?"please "+step.Name+". Then say “continue”.":"this part is private, so I didn’t learn it. Do it yourself, then say “continue”."));
        switch(await world.Bring(step,token)){
            case JobWindow.NotOpen:return Stuck("I couldn’t open "+step.AppName+".");
            case JobWindow.Several:return new(JobStop.Stuck,Where+step.AppName+" has more than one window. Click the one to use, then say “try again”.");
            case JobWindow.Private:return new(JobStop.Yours,Where+"this window is private, so I don’t work in it. Do that step yourself, then say “continue”.");
            case JobWindow.Refused:return Stuck("I can’t work in "+step.AppName+".");
            case JobWindow.Elsewhere:return new(JobStop.Stuck,Where+"I couldn’t get to "+JobRules.Host(step.Site)+". Open that page, then say “try again”.");
        }
        if(step.Do is JobDo.Show or JobDo.Go)return null;
        if(step.Do==JobDo.Key)return await Key(world,step,token);
        if(step.Do==JobDo.Fill)return await FillIn(world,step,token);

        var found=await Look(world,step,token);
        if(found.Sight!=JobSight.One)return Missing(step,found);
        if(step.Do==JobDo.Set && found.On==step.On)return null; // Already as it was left.
        if(JobRules.Pays(found.Label))return new(JobStop.Yours,Where+"I never pay. Press “"+found.Label+"” yourself if you want it, then say “continue”.");
        if((found.Elsewhere!=null || world.Asks(step,found.Label)) && Ask(JobRules.Say(step with{Name=found.Label})+Moved(step,found)) is {} ask)return ask;
        await Do(world,step,found,null,token);
        if(step.Do==JobDo.Set && !await Until(world,step,f=>f.On==step.On,token))
            return new(JobStop.Stuck,Where+"I pressed “"+found.Label+"”, but I can’t see that it is "+(step.On==true?"on":"off")+". Check it, then say “continue”.");
        return null;
    }
    // The same name in another part of the window can be about something else.
    static string Moved(JobStep step,JobFound found)=>found.Elsewhere==null?"":" in "+(found.Elsewhere.Trim().Length==0?"another part of the window":"“"+found.Elsewhere+"”")+", not in “"+(step.Do==JobDo.Key?"":step.Place)+"”";
    // Null when this exact action was just approved.
    JobReply? Ask(string what){
        if(approved==what)return null;
        Asked=what;approved=null;
        return new(JobStop.Approve,Where+what+"?");
    }
    JobReply Missing(JobStep step,JobFound found)=>found.Sight switch{
        JobSight.Many=>Stuck("I see more than one "+Field(step)+" in "+step.AppName+"."),
        JobSight.Off=>Stuck(Field(step)+" is turned off in "+step.AppName+"."),
        _=>Stuck("I can’t find "+Field(step)+" in "+step.AppName+".")};

    // The next control is often still loading. Waiting for it also checks the step before.
    static async Task<JobFound> Look(IJobWorld world,JobStep step,CancellationToken token){
        JobFound found=new(JobSight.None);
        for(int spent=0;;spent+=LookMs){
            await world.Hold(token);
            found=await world.Find(step,token);
            if(found.Sight==JobSight.One || spent>=FindMs)return found;
            await world.Wait(LookMs,token);
        }
    }
    static async Task<bool> Until(IJobWorld world,JobStep step,Func<JobFound,bool> ok,CancellationToken token){
        for(int spent=0;;spent+=LookMs){
            await world.Hold(token);
            if(await world.Find(step,token) is {Sight:JobSight.One} now && ok(now))return true;
            if(spent>=CheckMs)return false;
            await world.Wait(LookMs,token);
        }
    }
    async Task Do(IJobWorld world,JobStep step,JobFound found,string? text,CancellationToken token){
        await world.Hold(token);
        try{await world.Act(step,found,text,token);}
        finally{sent|=world.Sent;}
    }

    static JobStep Into(JobStep key)=>key with{Do=JobDo.Fill,Name=key.Place,Place=""};
    async Task<JobReply?> Key(IJobWorld world,JobStep step,CancellationToken token){
        // Enter in a search field looks something up. Anywhere else it can send or accept.
        bool search=step.Name=="Enter" && JobRules.SearchField(step.Place);
        // Copied text from outside this job can be anything, also a password.
        bool ask=step.Name switch{"Enter"=>!search,"Ctrl+V"=>copied==null || copied!=world.Clip,"Ctrl+S" or "Ctrl+P" or "Ctrl+X"=>true,_=>false};
        JobFound found=new(JobSight.None);
        if(step.Role.Length>0){
            found=await Look(world,Into(step),token);
            if(found.Sight!=JobSight.One)return Missing(Into(step),found);
        }
        if(ask && Ask(JobRules.Say(step)) is {} question)return question;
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
        if(step.How=="recycle" && Ask("Move "+shown+" to the Recycle Bin") is {} ask)return ask;
        await world.Hold(token);
        string? why;
        try{(why,files[n])=await world.File(step,path,name,token);}
        finally{sent|=world.Sent;}
        if(why==null){ids[n]=step.How=="recycle"?null:world.FileId(files[n]);return null;}
        words=null;sent=false; // It says itself that it wasn't done, so trying again is safe.
        return Stuck(why);
    }
    async Task<JobReply?> FillIn(IJobWorld world,JobStep step,CancellationToken token){
        string? text=words??step.Words;
        if(text!=null && step.Slot.Length>0)values[step.Slot]=text;
        if(text==null)return new(JobStop.Fill,Where+"what should I put in "+Field(step)+"?");
        var found=await Look(world,step,token);
        if(found.Sight!=JobSight.One)return Missing(step,found);
        if(found.Text==text)return null;
        if(found.Elsewhere!=null && Ask("Type in "+Field(step)+Moved(step,found)) is {} ask)return ask;
        // What the one before in this same request left there was typed by Godview itself.
        if(found.Text is {Length:>0} && !replace && !Typed.Contains((Field(step),found.Text)))return new(JobStop.Replace,Where+Field(step)+" already has words in it. Should I replace them?");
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
