using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

// A routine that is being made or changed. Bad: the step that Godview can't do, or -1.
internal sealed record RoutineOpen(string Name,List<string> Steps,ShownJob? Old=null,int Bad=-1);
// What one step came to. Over: why nothing may follow it. Talked: the person answered or typed, so their hands were busy.
internal enum RoutineOver{No,RanOut,Dropped,Took}
internal readonly record struct RoutineResult(StepEnd End,string Why="",RoutineOver Over=RoutineOver.No,bool Talked=false);

// Dispatcher-owned. Routines are made by talking, saved after a yes, and run by their name.
// Each step goes through Run like any other request, so questions, "stop" and the person's own
// mouse work as always. A routine never gives permission for a step.
public partial class Popup{
    (DateTime Changed,List<string> Names)? routineNames;
    RoutineRun? routine,routineWaiting;
    long routineWaitingUntil;
    // While one of its steps runs, only questions are spoken. The end is spoken once, for all of them.
    RoutineRun? routineActing;
    // Set by Run: the person's own mouse or keyboard stopped it, or it was cancelled halfway.
    bool routineTakeover,routineCut;
    // The step that runs now came from the routine itself. Everything else that arrives is the person.
    bool routineCalling;
    CancellationToken? routineOwn;
    // The answer to the question of this step, and what the step said before the person said something.
    bool? routineReply;
    string? routineSaid;
    bool routineTalked;
    // The mouse and keyboard as they were after the last step.
    Desktop.Activity? routineRest;
    bool RoutineQuiet=>routine!=null && routineActing==routine && !WindowsQuestionOpen;
    const string RoutinesOff="I can keep a routine with a name, but that is switched off. Turn on “Routines with a name” in Settings.";
    const int RoutineWindowMs=20000;

    // The names are compared with every short sentence, so the file is read again only after a change.
    IReadOnlyList<string> RoutineNames(){
        try{
            var changed=System.IO.File.GetLastWriteTimeUtc(System.IO.Path.Combine(Folder,"shown-jobs.bin"));
            if(routineNames is not {} known || known.Changed!=changed)routineNames=known=(changed,jobs.List().Where(RoutineText.Is).Select(j=>j.Name).Where(n=>!RoutineText.Taken(n) && !KnownAction(n)).ToList());
            return known.Names;
        }catch(Exception ex) when(StorageProblem(ex)){return noNames;}
    }
    bool RoutineAsked(string q)=>q.Length<=1200 && (!NewParts.Routines?RoutineText.Wanted(q):RoutineText.Read(q,RoutineNames()).Ask!=RoutineAsk.None || (RoutineText.ForgetIt(q) || RoutineText.ChangeIt(q)) && RoutineLast()!=null);
    ShownJob? RoutineLast()=>jobLast!=default && Now<=jobLastUntil-(JobIdleMinutes-3)*60000L && jobs.Find(jobLast) is {} job && RoutineText.Is(job)?job:null;

    // The only steps a routine may hold: the ones that may wait, windows by name, and a job that was shown.
    // A fixed rule knows each of them, so nothing is left to a model.
    async Task<StepKind> ReadRoutine(string step,CancellationToken token){
        if(step.Length is <4 or >200 || JobRules.PrivateText(step))return StepKind.No;
        if(await ReadDelayed(step,token) is {} act)return act.Question!=null?StepKind.Asks:StepKind.Yes;
        if(Desktop.NamedWindowGoal(step) is {} window)
            return AppWindows.Programs.ContainsKey(window.App) || await Task.Run(()=>Apps.Has(window.App),token)?window.Kind=="close"?StepKind.Asks:StepKind.Yes:StepKind.No;
        var (ask,name,_)=JobPhrases.Read(step,JobNames());
        return NewParts.Jobs && ask==JobAsk.Run && jobs.Find(name) is {} job && !RoutineText.Is(job)?StepKind.Asks:StepKind.No;
    }

    // Null means "not about a routine".
    async Task<string?> RoutineAnswer(string q,JobOpen? open,CancellationToken token){
        if(!NewParts.Routines)return RoutineText.Wanted(q)?RoutinesOff:null;
        if(open?.Routine is {} making && await RoutineReply(q,open,making,token) is string reply)return reply;
        var (ask,name,text)=RoutineText.Read(q,RoutineNames());
        if(ask==RoutineAsk.None && RoutineLast() is {} last){
            if(RoutineText.ForgetIt(q))(ask,name)=(RoutineAsk.Delete,last.Name);
            else if(RoutineText.ChangeIt(q))(ask,name)=(RoutineAsk.Change,last.Name);
        }
        if(ask==RoutineAsk.None)return null;
        if(ask==RoutineAsk.List)return RoutineList();
        if(ask==RoutineAsk.Make)return await RoutineMake(name,text,token);
        if(jobs.Find(name) is not {} job || !RoutineText.Is(job))return null;
        JobIsLast(job);
        var steps=job.Steps.Select(s=>s.Name).ToList();
        switch(ask){
            case RoutineAsk.Show:return $"“{job.Name}” does this: {string.Join(", ",steps)}.\n\n"+RoutineText.List(steps);
            case RoutineAsk.Delete:
                Ask(new(null,0,null,false,Job:new(JobQuestion.Delete,Job:job)),45);
                return $"Forget “{job.Name}”? It can’t be brought back.";
            case RoutineAsk.Change when text.Length==0:
                Ask(new(null,0,null,false,Job:new(JobQuestion.Change,Routine:new(job.Name,steps,job))),120);
                return $"“{job.Name}” does this: {string.Join(", ",steps)}. What should I change?\n\n"+RoutineText.List(steps);
            case RoutineAsk.Change or RoutineAsk.Add or RoutineAsk.Take:return await RoutineChange(new(job.Name,steps,job),text,ask,token);
            case RoutineAsk.GoOn:
                if(routineWaiting is not {} half || Now>routineWaitingUntil || !half.Same(job))return $"“{job.Name}” isn’t waiting to go on. Say “{job.Name}” to start it.";
                _=RoutineGo(half);return "";
            default:return RoutineStart(job);
        }
    }
    string RoutineStart(ShownJob job){JobIsLast(job);_=RoutineGo(new(job.Name,job.Steps.Select(s=>s.Name).ToList(),job.Id,job.Saved));return "";}
    // The routine that these words would start, in any of the ways to say it.
    string? RoutineStarts(string q){
        if(!NewParts.Routines)return null;
        if(RoutineText.Read(q,RoutineNames()) is {Ask:RoutineAsk.Run or RoutineAsk.GoOn} start)return start.Name;
        return JobPhrases.Maybe(q) && JobPhrases.Read(q,JobNames()) is {Ask:JobAsk.Run} run && jobs.Find(run.Name) is {} job && RoutineText.Is(job)?job.Name:null;
    }
    // After a change, a new name or its end, nothing of the old one goes on.
    void RoutineChanged(Guid id){
        if(routineWaiting?.Id==id)routineWaiting=null;
        if(routine?.Id==id)routine=null;
    }
    // A name that already does something would take that away.
    async Task<bool> RoutineTaken(string name,CancellationToken token)=>
        RoutineText.Name(name)==null || RoutineText.Taken(name) || RoutineText.Read(name,noNames).Ask!=RoutineAsk.None || JobPhrases.Read(name,noNames).Ask!=JobAsk.None ||
        KnownAction(name) || WindowsControl.YesNo(name)!=null || StopWords(name) || await ReadRoutine(name,token)!=StepKind.No || await ReadRoutine("open "+name,token)!=StepKind.No;
    // Null when a routine may be called that from now on.
    async Task<string?> RoutineName(ShownJob job,string name,CancellationToken token)=>
        await RoutineTaken(name,token)?$"“{name}” already means something to me. Choose another name.":
        job.Steps.FirstOrDefault(s=>RoutineText.Starts(s.Name,[name])) is {} loop?$"“{loop.Name}” is a step in it, and with that name it would start itself. Choose another name.":null;

    // --- What the person says while one runs
    // The step's own words are never a routine, so none can start itself or another one.
    bool RoutineOwns(CancellationToken token)=>routineCalling || routineOwn is {} own && own==token;
    bool RoutineStepIsJob(string q)=>NewParts.Jobs && JobPhrases.Maybe(q) && JobPhrases.Read(q,JobNames()) is {Ask:JobAsk.Run} run && jobs.Find(run.Name) is {} job && !RoutineText.Is(job);
    // An answer to the step's question goes on with it. "Continue" changes nothing. Everything else ends the
    // routine first. Not null: this is all there is to say.
    string? RoutineHears(string q,WindowsOpen asked){
        if(routine is not {} run)return null;
        bool open=asked with{Click=false}!=nothingOpen;
        string cmd=Actions.CommandText(q);
        if(RoutineText.Stops(q,run.Name)){routine=routineWaiting=null;return $"I stopped “{run.Name}”.";}
        if(asked.Job?.Why!=JobStop.Fill && RoutineText.Pauses(q)){RoutineStop();return $"I stopped “{run.Name}”. Say “continue {run.Name}” for the rest.";}
        if(open && asked.Job==null){
            if(WindowsControl.Unclear(cmd))return null; // It asks again.
            if(WindowsControl.YesNo(ReplyTo(asked,cmd)) is bool yes){routineReply=yes;return null;}
        }
        bool more=RoutineText.Read(q,RoutineNames()) is {Ask:RoutineAsk.Run or RoutineAsk.GoOn} again && again.Name==run.Name;
        if(asked.Job?.Why!=JobStop.Fill && (more || asked.Job==null && RoutineText.GoesOn(q))){
            routineTalked=true;
            if(open)Ask(asked with{Click=false},45);else routineSaid??=Answer.Text;
            return $"“{run.Name}” is already running."+(open?" It waits for your answer.":"");
        }
        if(asked.Job!=null)return null; // JobTurn finds out whether it was an answer.
        // This step was finished, so going on later must not repeat it.
        if(!open && routineActing==run && !routineCut && Answer.Text.Length>0){var (end,why)=RoutineRun.Read(Answer.Text);run.Ended(run.At,end,why);}
        RoutineStop();
        return null;
    }
    void RoutineStop(){
        if(routine is not {} run)return;
        routine=null;Flow(0,"routine ended by the person");
        Caption($"I stopped “{run.Name}”. Say “continue {run.Name}” for the rest.");
    }
    // Speech that takes something back never reaches Run. It ends the routine too.
    partial void RoutineTakenBack()=>RoutineStop();
    partial void StopsRoutine(string words,ref bool stopped){
        if(routine is not {} run)return;
        bool all=RoutineText.Stops(words,run.Name);
        if(!all && !RoutineText.Pauses(words))return;
        stopped=true;routine=null;if(all)routineWaiting=null;
        ResetTurns();EndTurn();if(Live)State(1,"Listening");
        Caption($"I stopped “{run.Name}”."+(all?"":$" Say “continue {run.Name}” for the rest."));
    }
    // "No, set the volume to 20" is the answer to "Should I save it?", not a correction of an earlier request.
    partial void AsksAboutRoutine(ref bool asks)=>asks=WindowsQuestionOpen && windowsOpen.Job?.Routine!=null;
    string RoutineList(){
        var all=jobs.List().Where(RoutineText.Is).ToList();
        if(all.Count==0)return "You have no routines yet. Say, for example, “when I say streaming time, open OBS and Discord”.";
        return $"You have {(all.Count==1?"1 routine":all.Count+" routines")}: {string.Join(", ",all.Take(8).Select(j=>"“"+j.Name+"”"))}{(all.Count>8?" and more":"")}.\n\n"+
            string.Join("\n",all.Select(j=>j.Name+": "+string.Join(", ",j.Steps.Select(s=>s.Name))));
    }

    async Task<string> RoutineMake(string name,string body,CancellationToken token){
        var old=jobs.Find(name);
        if(old!=null && !RoutineText.Is(old))return $"“{old.Name}” is a job you showed me. Choose another name for the routine.";
        if(await RoutineTaken(name,token))
            return $"“{name}” already means something to me. Choose another name.";
        if(body.Length==0){
            Ask(new(null,0,null,false,Job:new(JobQuestion.Change,Routine:new(name,[],old))),120);
            return $"What should I do when you say “{name}”?";
        }
        return await RoutineOffer(new(name,await RoutineText.Split(body,s=>ReadRoutine(s,token)),old),token);
    }
    async Task<string> RoutineChange(RoutineOpen now,string text,RoutineAsk ask,CancellationToken token){
        if(now.Steps.Count==0)return await RoutineOffer(now with{Steps=await RoutineText.Split(text,s=>ReadRoutine(s,token))},token);
        var edit=await RoutineText.Change(now.Steps,text,ask,s=>ReadRoutine(s,token));
        if(edit.Why.Length==0)return await RoutineOffer(now with{Steps=edit.Steps},token);
        Ask(new(null,0,null,false,Job:new(JobQuestion.Change,Routine:now)),120);
        return edit.Why+"\n\n"+RoutineText.List(now.Steps);
    }
    // Says the whole routine back. Nothing is saved before the yes.
    async Task<string> RoutineOffer(RoutineOpen now,CancellationToken token){
        var steps=now.Steps;
        if(steps.Count==0)return "You didn’t say what it should do, so I saved nothing.";
        if(steps.Count>RoutineText.Most)return $"A routine can have up to {RoutineText.Most} steps. That is {steps.Count}. Nothing was saved.";
        var kinds=new List<StepKind>();
        string[] names=[..RoutineNames(),now.Name];
        bool Loops(string step)=>RoutineText.Starts(step,names);
        foreach(string step in steps)kinds.Add(Loops(step)?StepKind.No:await ReadRoutine(step,token));
        int bad=kinds.IndexOf(StepKind.No);
        Ask(new(null,0,null,false,Job:new(JobQuestion.Save,Routine:now with{Bad=bad})),120);
        if(bad>=0){
            string step=steps[bad];
            string why=Loops(step)?"Those words start a routine, and a routine can’t start itself or another one":Regex.IsMatch(step,@"(?i)\b(?:screen|monitor|display)\b")?"I can’t find that app or that screen on this PC":RoutineText.Opens(step)!=null?"I can’t find that on this PC":"A routine can’t do that. It can open apps, sites, folders and Settings pages, place and close windows, set the sound, brightness, Wi-Fi and Bluetooth, control music, and do jobs you showed me";
            return $"I don’t know how to do “{step}”. {why}. Say it another way, or say “leave it out”.\n\n"+RoutineText.List(steps,kinds);
        }
        return $"When you say “{now.Name}”, I’ll {RoutineSaid(steps)}. {(now.Old==null?"Should I save it?":"Should I save that change?")}\n\n"+RoutineText.List(steps,kinds);
    }
    static string RoutineSaid(List<string> steps)=>steps.Count==1?steps[0]:string.Join(", ",steps.SkipLast(1))+" and "+steps[^1];

    async Task<string?> RoutineReply(string q,JobOpen open,RoutineOpen making,CancellationToken token){
        string cmd=Actions.CommandText(q);
        bool? yes=WindowsControl.YesNo(cmd);
        // Another whole routine, or the name of one, is a new request.
        if(RoutineText.Read(q,RoutineNames()).Ask is RoutineAsk.Make or RoutineAsk.Run or RoutineAsk.List)return null;
        bool leave=making.Bad>=0 && RoutineText.LeaveOut(q) && !RoutineText.ForgetIt(q);
        if(!leave && (yes==false || RoutineText.ForgetIt(q) || RoutineText.Drops(q)))return making.Old==null?"Okay. I saved nothing.":"Okay. I left it as it was.";
        if(open.Kind==JobQuestion.Save && making.Bad>=0){
            var steps=making.Steps.ToList();steps.RemoveAt(making.Bad);
            if(leave)return await RoutineOffer(making with{Steps=steps,Bad=-1},token);
            var better=await RoutineText.Split(q,s=>ReadRoutine(s,token));
            if(better.Count>0 && await ReadRoutine(better[0],token)!=StepKind.No){steps.InsertRange(making.Bad,better);return await RoutineOffer(making with{Steps=steps,Bad=-1},token);}
        }else if(open.Kind==JobQuestion.Save && (yes==true || Regex.IsMatch(cmd,@"(?i)^(?:yes,? )?(?:save|keep) (?:it|that|this)[.!]?$"))){
            var next=RoutineText.Steps(making.Steps);
            ShownJob? saved;
            if(making.Old is {} old)saved=jobs.Change(old,old with{Steps=next,Saved=DateTimeOffset.UtcNow})?jobs.Find(old.Id):null;
            else saved=jobs.Add(making.Name,next,DateTimeOffset.UtcNow);
            if(saved==null)return $"“{making.Name}” was changed meanwhile, so I left it.";
            RoutineChanged(saved.Id);JobIsLast(saved);
            return $"Saved. Say “{saved.Name}” when you want it.";
        }else{
            // "No, put it on the right screen": what should be different.
            string wish=Regex.Replace(cmd,@"(?i)^(?:(?:no|nope|yes|yeah|almost|but|and|well|actually|wait|sorry|oh|okay|instead|rather|i mean|i meant)[, ]+)+","");
            var edit=making.Steps.Count==0?new RoutineText.Edit(await RoutineText.Split(wish,s=>ReadRoutine(s,token))):await RoutineText.Change(making.Steps,wish,RoutineAsk.Change,s=>ReadRoutine(s,token));
            bool fits=edit.Why.Length==0 && edit.Steps.Count>0;
            if(fits && making.Steps.Count>0)foreach(string step in edit.Steps.Except(making.Steps))fits&=await ReadRoutine(step,token)!=StepKind.No;
            if(fits)return await RoutineOffer(making with{Steps=edit.Steps,Bad=-1},token);
            if(edit.Why.Length>0){Ask(new(null,0,null,false,Job:open),120);return edit.Why;}
        }
        // Once more. After that the words are more likely about something else.
        if(open.Again)return null;
        Ask(new(null,0,null,false,Job:open with{Again=true}),120);
        return open.Kind==JobQuestion.Save && making.Bad<0?"Say “yes” to save it, “no” to drop it, or what should be different.":"I didn’t understand that step. Say it another way, or say “no” to stop.";
    }

    // --- Running
    bool RoutineBusy=>session!=null || WindowsQuestionOpen || mode==4;
    async Task<bool> RoutineFree(RoutineRun run,int ms=600000){
        for(long end=Now+ms;routine==run && RoutineBusy;await Task.Delay(60))if(Now>end)return false;
        return routine==run;
    }
    async Task RoutineGo(RoutineRun run){
        interruptedTask=null;
        routine=run;routineWaiting=run;routineWaitingUntil=Now+JobIdleMinutes*60000L;routineTakeover=routineTalked=false;routineRest=null;
        var opened=new List<int>();
        void End(string why){if(routine==run){routine=null;Caption(why);}}
        void Took()=>End($"You took over, so I stopped “{run.Name}”. Say “continue {run.Name}” for the rest.");
        try{
            if(!await RoutineFree(run))return;
            routineRest=await RoutineHands(true);
            while(await RoutineFree(run) && run.Next() is int i){
                string step=run.Steps[i];
                if(!NewParts.Routines || !run.Same(jobs.Find(run.Id))){routineWaiting=null;End($"I stopped “{run.Name}”, because it was changed or switched off.");return;}
                if(routineTalked){routineTalked=false;routineRest=await RoutineHands(true);continue;}
                // The person's own mouse or keyboard ends all of it, also between two steps.
                if(RoutineMoved){Took();return;}
                Caption($"{i+1} of {run.Steps.Count} · {step}");Flow(0,$"routine step {i+1} of {run.Steps.Count}");
                if(run.OpenedHere(i) && !await RoutineWindow(run,step)){
                    if(routine!=run)return;
                    if(RoutineMoved){Took();return;}
                    run.Ended(i,StepEnd.Failed,"its window didn’t appear");continue;
                }
                if(!await RoutineFree(run))return;
                var (end,why,over,talked)=await RoutineStep(run,step);
                if(routine!=run)return;
                if(end!=StepEnd.Waiting)run.Ended(i,end,why);
                switch(over){
                    case RoutineOver.Took:Took();return; // This step can be done again later.
                    // Nobody said yes or no, so nothing that comes after it may happen.
                    case RoutineOver.RanOut or RoutineOver.Dropped:
                        routine=null;
                        await RoutineSay(run,(over==RoutineOver.RanOut?$"I got no answer about “{step}”":$"“{step}” was not finished")+$", so I stopped “{run.Name}”. Say “continue {run.Name}” for the rest.");
                        return;
                }
                routineRest=await RoutineHands(talked || routineTalked);routineTalked=false;
                if(routine==run && routineRest==null){Took();return;}
                if(end is StepEnd.Done or StepEnd.Unsure && RoutineText.Opens(step)!=null)opened.Add(i);
            }
            if(routine!=run)return;
            // An app can take a while. Its answer said only that it was asked to open.
            long until=Now+RoutineWindowMs;
            foreach(int i in opened){
                bool? there=await RoutineSees(RoutineText.Opens(run.Steps[i])!);
                while(there==false && Now<until && routine==run){await Task.Delay(400);there=await RoutineSees(RoutineText.Opens(run.Steps[i])!);}
                if(there!=null)run.Ended(i,there==true?StepEnd.Done:StepEnd.Unsure);
            }
            if(!await RoutineFree(run))return;
            routineWaiting=null;routine=null;
            await RoutineSay(run,run.Summary());
        }catch(Exception ex) when(ex is InvalidOperationException or TimeoutException or OperationCanceledException || StorageProblem(ex)){
            End($"I stopped “{run.Name}”. "+(StorageProblem(ex)?"I couldn’t read it any more.":ex.Message));
        }finally{if(routine==run)routine=null;}
    }
    // Null while the person is still busy with them. After an answer or a start, the hands get a moment to rest.
    async Task<Desktop.Activity?> RoutineHands(bool settle){
        try{
            var at=Desktop.Measure();
            if(!settle)return Desktop.InputHeld()?null:at;
            for(long end=Now+2500;Now<end;){
                await Task.Delay(150);
                var next=Desktop.Measure();
                if(!Desktop.InputHeld() && at.SameInput(next))return next;
                at=next;
            }
        }catch(InputTakeoverException){}
        return null;
    }
    bool RoutineMoved{
        get{
            if(routineRest is not {} rest)return false;
            try{return Desktop.InputHeld() || !rest.SameInput(Desktop.Measure());}catch(InputTakeoverException){return true;}
        }
    }
    // Null when the words don't name an app, such as a website.
    async Task<bool?> RoutineSees(string app){
        var name=new Desktop.NamedWindow("show",JobRules.Plain(app));
        try{return await Task.Run(()=>Desktop.FindNamed(name)).WaitAsync(TimeSpan.FromSeconds(4)) is {} found?found.Window!=null:null;}
        catch(TimeoutException){return false;}
    }
    async Task<bool> RoutineWindow(RoutineRun run,string step){
        for(long end=Now+RoutineWindowMs;Now<end && routine==run && !RoutineMoved;await Task.Delay(300))if(await RoutineSees(RoutineText.About(step))!=false)return routine==run;
        return false;
    }
    async Task<RoutineResult> RoutineStep(RoutineRun run,string step){
        using var limit=new CancellationTokenSource(TimeSpan.FromSeconds(15));
        // Read again, because an app can be gone and a screen unplugged since it was saved.
        if(await ReadRoutine(step,limit.Token)==StepKind.No)return new(StepEnd.Failed,RoutineText.Opens(step)!=null?"I can’t find it on this PC any more":"it isn’t available now");
        // An app that opened behind the others is meant by its name. The normal way only takes a browser in front.
        var act=await ReadDelayed(step,limit.Token)??(Desktop.NamedWindowGoal(step) is {Kind:not "close"}?new DelayedAct(null,async(said,front,ct)=>await NamedWindowTurn(said,front,ct)??"That window isn’t there."):null);
        if(!await RoutineFree(run))return default;
        if(RoutineMoved)return new(StepEnd.Waiting,Over:RoutineOver.Took);
        routineActing=run;routineTakeover=routineCut=false;routineReply=null;routineSaid=null;
        bool asked=false;
        string? card=null;long cardUntil=0;
        try{
            Answer.Text="";routineCalling=true;
            // With automatic actions off, or when it can be too loud, the normal route asks.
            try{if(act is {Do:not null,Question:null} && Navigate.IsChecked==true)RunWaiting(step,act);else Run(step);}
            finally{routineCalling=false;}
            routineOwn=session?.Token;
            if(session==null && Answer.Text.Length==0)return new(StepEnd.Failed,"I couldn’t start it");
            // A question is part of its step. What follows waits for the answer.
            for(long end=Now+600000;routine==run;){
                if(!RoutineBusy){
                    // What cancelled it is told a moment later.
                    await Task.Delay(30);
                    if(!RoutineBusy)break;
                    continue;
                }
                if(mode==4){card=Answer.Text;cardUntil=expires;}
                else if(session==null){
                    if(windowsOpen.Job is {Why:JobStop.Takeover})return new(StepEnd.Unsure,Over:RoutineOver.Took); // Its own question goes on with the job.
                    asked=true;routineReply=null;
                }
                if(Now>end)return new(StepEnd.Failed,"it took too long");
                await Task.Delay(60);
            }
            if(routine!=run)return default;
            bool talked=asked || card!=null || routineReply!=null;
            if(routineTakeover)return new(StepEnd.Waiting,Over:RoutineOver.Took);
            // A card that was accepted is gone from the screen. This one was refused, or its time ran out.
            if(card!=null && Answer.Text==card)return Live && Now>=cardUntil?new(StepEnd.Waiting,Over:RoutineOver.RanOut):new(StepEnd.Declined,"you said no",Talked:true);
            if((asked || windowsOpen!=nothingOpen) && routineReply==null)return new(StepEnd.Waiting,Over:windowsOpen!=nothingOpen?RoutineOver.RanOut:RoutineOver.Dropped);
            if(routineReply==false)return new(StepEnd.Declined,"you said no",Talked:true);
            if(routineCut && routineReply==null)return new(StepEnd.Waiting,Over:RoutineOver.Dropped);
            var (how,why)=RoutineRun.Read(routineSaid??Answer.Text);
            return new(how,why,Talked:talked);
        }finally{if(routineActing==run)routineActing=null;routineOwn=null;}
    }
    async Task RoutineSay(RoutineRun run,string text){
        if(session!=null){Caption(text);return;}
        using var own=new CancellationTokenSource();
        session=own;
        try{await SayJob(run.Name,text,own.Token);if(!own.IsCancellationRequested)Caption(text);}
        catch(OperationCanceledException){}
        finally{if(session==own)await FinishWithSpeech(own);}
    }
}
