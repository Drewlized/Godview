using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

// Questions during a whole job: one for the job, and one each time for what can't be taken back.
public partial class Popup
{
    // "Yes" or a click answers it, also while automatic actions are on. The same question as in the second look.
    async Task AskInJob(string goal,string text,string button,CancellationToken token){
        DropWindowsQuestion();secondLook=true;
        try{
            var open=Review(goal,text,button,token);
            if(Live){CodeHint.Text="Say “yes” or “no”";Caption(text);}
            await open;
        }finally{secondLook=false;}
    }
    /// <summary>An app that the request doesn't name and this job didn't open is asked about once.</summary>
    async Task<(string? Text,bool Asked)> AllowApp(string goal,IntPtr h,string act,LongTask job,CancellationToken token){
        if(act is "open" or "scroll")return (null,false);
        string app=await Task.Run(()=>Desktop.JobApp(h),token);
        if(h==0 || app=="")return ("Stopped · I can’t tell which app that is.",false);
        if(job.Knows(app) || WholeJob.NamesApp(goal,app))return (null,false);
        long asked=job.Now;string title=Desktop.Name(h);
        await AskInJob(goal,$"Go on in “{title}”? You didn’t name this app.","Allow app",token);
        job.Waited(asked);job.Allow(app);
        return (null,true);
    }
    /// <summary>A step the person did not name. Null when it may be done now, or why not.</summary>
    async Task<string?> AllowJobStep(string goal,IntPtr h,string act,string value,string desc,string step,List<string> pressed,LongTask job,CancellationToken token,int traceId,bool form=false,string? own=null){
        var (answer,why)=await Task.Run(()=>Desktop.JudgeJobStep(h,act,value,desc),token);
        if(answer==Desktop.JobStep.Leave)return "Stopped · "+why;
        if(act is not ("scroll" or "switch")){
            var facts=await Task.Run(()=>Desktop.Facts(h,act,value),token);
            var found=SecondCheck.Examine(goal,facts,pressed,LastFor(goal),askedOverSound);
            // What the person said not to do stays undone, whatever was allowed.
            if(found.Look==SecondCheck.Look.Stop)return (job.Pressed==""?"":$"I pressed {job.Pressed}. ")+found.Text;
            // That a step was not named is what the one question is about. Every other doubt is asked by itself.
            if(found.Look==SecondCheck.Look.Ask && found.Why is not ("untraced" or "inferred") &&
                // "The details from my note in Notepad": Notepad is where the words come from, not where they go.
                !(found.Why=="app" && (act=="click" || job.Notes.Count>0)))answer=Desktop.JobStep.Ask;
            Flow(traceId,$"job step {act} {answer} {why} {found.Why}");
            // Nobody named it, and it does more than show something. One yes for ordinary steps doesn't cover that.
            if(act=="click" && found.Look!=SecondCheck.Look.Fine && (WholeJob.Acts(facts.Target) || facts.Kind is "CheckBox" or "RadioButton" || facts.Kind=="Button" && Desktop.InSettings(h)))answer=Desktop.JobStep.Ask;
            // "Are you sure?" after a step that lasts: the answer is the person's, also when the step itself was allowed.
            if(act=="click" && job.Lasted && LongTask.SaysYes(facts.Target))answer=Desktop.JobStep.Ask;
            if(act=="click")pressed.Add(facts.Target);
        }
        if(act=="type" && job.Unseen(value,goal) is {} number){desc=$"I haven’t seen “{number}” in any window of this job. Type it anyway";answer=Desktop.JobStep.Ask;}
        // A page must not be able to talk the model into sending words of another window away. Typing in the address bar is sending too.
        if(act=="type" && Desktop.Browser(h) && job.Brought(value,goal,h) && !(form && job.Notes.Count>0 && job.Start(h) && WholeJob.FillsForm(goal))){
            desc="This may come from another window, and it goes into a web page. "+desc;answer=Desktop.JobStep.Ask;
        }
        // What has a question of its own is never part of the one yes for the job.
        if(own!=null)answer=Desktop.JobStep.Ask;
        token.ThrowIfCancellationRequested();
        long asked=job.Now;
        if(answer==Desktop.JobStep.Ask){await AskInJob(goal,step+"\n\n"+(own??desc+"?"),"Allow step",token);job.Waited(asked);}
        else if(!job.Allowed){
            await AskInJob(goal,"To do this job I need steps you didn’t name. The first one: "+desc+".\nMay I do the ordinary steps? I still ask before I send, buy or delete anything.","Allow job",token);
            job.Waited(asked);job.Allowed=true;
        }
        else{Thread(step,desc);await System.Windows.Threading.Dispatcher.Yield(System.Windows.Threading.DispatcherPriority.Background);}
        return null;
    }
    // "Change the title to Summer plan, add a last line that says Saturday, and save it". Each change is checked before the next one.
    async Task<string?> EditingTurn(string q,IntPtr target,CancellationToken token){
        if(!LongerJobs.On || Intent.IsDiscussion(q) || WholeJob.Editing(q) is not {} parts)return null;
        cancelKey=cancelKey||RegisterHotKey(handle,2,0x4000,27);
        async Task<string?> Text(){
            try{return (await Task.Run(()=>Desktop.ReadTextSpot(target),token).WaitAsync(TimeSpan.FromSeconds(4),token))?.Text;}
            catch(Exception e)when(e is TimeoutException or System.Windows.Automation.ElementNotAvailableException or System.Runtime.InteropServices.COMException or InvalidOperationException && e is not OperationCanceledException){return null;}
        }
        if(target==0 || await Text() is not {} text)return null;
        string said="",first=text;
        UndoLog.Begin(TaskHistoryRules.Keep(q).Text);
        for(int i=0;i<parts.Length;i++){
            await TaskCheckpoint(token);
            string? done=await EditTurn(parts[i],false,target,token,true);
            string? now=await Text();
            if(done==null || now==null || now==text)return (said+(done??$"I can’t tell how to do this part: “{parts[i]}”.")+(i+1<parts.Length || WholeJob.Save(q)!=null?" I stopped there.":"")).Trim();
            said+=done+" ";text=now;
        }
        if(WholeJob.Save(q) is not {} saving)return said.Trim();
        if(Navigate.IsChecked!=true)await Review(q,saving.Name==""?"Save it?":$"Save it as “{saving.Name}”?","Save",token);
        var kept=await SaveStep(q,saving,target,"Saving",token);
        if(kept.Saved && saving.Name=="")SavesAgain(target,first);
        else if(kept.Saved)UndoLog.Add(new("none",$"saved it as “{saving.Name}”",Why:"that file stays"));
        return said+(kept.Saved?kept.Text:"It isn’t saved. "+kept.Text);
    }
    /// <summary>
    /// Stands before the changes of a job, so it comes last when the job is put back: the old text is saved again, and the file is as it was too.
    /// </summary>
    static void SavesAgain(IntPtr h,string? before){
        var job=UndoLog.Current;
        UndoLog.Last(new("setting","saved the file"){Back=ct=>Task.Run(()=>{
        // Later words of the person can stand beside the text that went back. Saving those is up to them, so the whole text has to be the one from before.
        string? now=null;try{now=Desktop.ReadTextSpot(h)?.Text;}catch(Exception e)when(e is System.Windows.Automation.ElementNotAvailableException or System.Runtime.InteropServices.COMException or InvalidOperationException && e is not OperationCanceledException){}
        if(job==null || before==null || now!=before)return "the old text is back in the window but not saved, because it holds something else too";
        try{return Desktop.SaveNow(h,"","",()=>{},ct).Saved?null:"the old text is back in the window but not saved";}
        catch(Exception e)when(e is InvalidOperationException or System.ComponentModel.Win32Exception or System.Windows.Automation.ElementNotAvailableException or System.Runtime.InteropServices.COMException && e is not OperationCanceledException){return "the old text is back in the window but not saved";}
        },ct)});
    }
    async Task<(bool Saved,string Text)> SaveStep(string goal,WholeJob.Saving saving,IntPtr h,string step,CancellationToken token,Action? sending=null){
        await TaskCheckpoint(token);RequireReadyToDispatch();
        State(2,"Acting");Thread(step,saving.Name==""?"Saving…":$"Saving it as “{saving.Name}”…");
        using var view=await ClearView.Begin(this,h,token);
        return await Task.Run(()=>Desktop.SaveNow(h,saving.Name,saving.Place,()=>{RequireReadyToDispatch();sending?.Invoke();},token),token);
    }
    const string LaterJob="That is for later, so I did nothing now. I can’t do a whole job by myself at another time yet. Ask me again when it’s time.";
    /// <summary>Does what needs no planning first: the Settings page, the app to open, and reading what the request points at.</summary>
    async Task<string> WholeTurn(string q,IntPtr target,CancellationToken token,int traceId){
        if(WholeJob.ForLater(q))return LaterJob;
        var job=new LongTask();
        try{return await WholeSteps(q,target,token,traceId,job);}
        // A press has no way back. When other parts of the job can be undone, the undo says what stays.
        finally{if(job.Pressed!="" && UndoLog.Current?.Steps.Any(s=>s.CanGoBack)==true)UndoLog.Add(new("none","pressed "+job.Pressed));}
    }
    async Task<string> WholeSteps(string q,IntPtr target,CancellationToken token,int traceId,LongTask job){
        await Desktop.FrontSettles(token);
        if(WholeJob.Reply(q) is {} reply && target!=0){
            if(await Task.Run(()=>Desktop.AnswerBox(target,q),token) is not {} box)return $"I can’t find one empty box for a reply in “{Desktop.Name(target)}”. Click into the box, then ask again. I didn’t send anything.";
            return await Operate(q,target,token,traceId,going:job,first:new Proposal("click",box.Id,0,0){View=box.View},then:new Proposal("type",reply,0,0),finished:async()=>{
                for(int i=0;i<8;i++){if(await Task.Run(()=>Desktop.BoxHolds(target,q,reply),token))return $"I wrote it in “{box.Label}”. I didn’t send it.";await Task.Delay(200,token);}
                return "Stopped · I typed it, but I can’t see it in the box. Please check it. I didn’t send it.";
            });
        }
        // "With the details from my note in Notepad": the window that was named is read, and stays where it is.
        // Not with an online model: a note would leave the PC without a question.
        if(brain.Online==null)foreach(var (window,title,text) in await Task.Run(()=>Desktop.NamedNotes(q,target),token)){
            string noted=string.Join("\n",text.Split('\n').Select(l=>l.Trim()).Where(l=>l!="").Select(l=>"Text: "+l));
            job.Read(window,title,noted,DraftEvidence.Filter,q);job.Notes.Add(noted);
        }
        if(WholeJob.SettingsPath(q) is {} path && WindowsSettings.Find(path) is {} page){
            await TaskCheckpoint(token);RequireReadyToDispatch();State(2,"Acting");Thread(q,"Opening "+page.Title+" in Settings…");
            windows.OpenPage(page.Uri);
            var front=target;
            for(int i=0;i<80 && !(front!=0 && Desktop.InSettings(front));i++){await Task.Delay(100,token);front=Desktop.Target(0);}
            if(front==0 || !Desktop.InSettings(front))return "Settings didn’t open in front, so I stopped.";
            await Task.Delay(900,token); // The page fills in a moment after the window.
            string did=$"Open the “{page.Title}” page in Settings";job.Did("open",did);previous=front;
            if(WholeJob.Turns(q) is {} turn){
                (string Id,bool On,object? View)? there=null;
                for(int i=0;i<12 && there==null;i++){if(i==5){RequireReadyToDispatch();windows.OpenPage(page.Uri);}there=await Task.Run(()=>Desktop.SwitchNamed(front,turn.Name,q),token);if(there==null)await Task.Delay(300,token);}
                // Not every Windows has every page. Then nothing there can be the switch, and looking around would only take minutes.
                if(there==null && !await Task.Run(()=>Desktop.Shows(front,page.Title),token))
                    return $"Settings didn’t open a “{page.Title}” page, so this Windows may not have it. I changed nothing.";
                string what=char.ToUpper(turn.Name[0])+turn.Name[1..],way=turn.On?"on":"off";
                if(there is {} found){
                    if(found.On==turn.On)return $"{what} is already {way}.";
                    return await Operate(q,front,token,traceId,done:[did],going:job,first:new Proposal("click",found.Id,0,0){View=found.View},
                        finished:async()=>{
                            for(int i=0;i<10;i++){
                                if((await Task.Run(()=>Desktop.SwitchNamed(front,turn.Name,q),token))?.On==turn.On)return $"{what} is {way} now.";
                                await Task.Delay(200,token);
                            }
                            return $"Stopped · I pressed it, but I can’t see that {turn.Name} is {way}. Please check it.";
                        });
                }
            }
            return await Operate(q,front,token,traceId,done:[did],going:job);
        }
        if(WholeJob.OpensAfterReading(q) is {} next && target!=0 && (PartApp(next)??WholeJob.OwnApp(next)) is {} app){
            Thread(q,"Reading "+Desktop.DisplayLabel(target)+"…");
            string tree=await Task.Run(()=>Desktop.Inspect(target,token),token);
            // A browser that just started shows its own buttons before it shows the page.
            for(int i=0;i<10 && Desktop.Browser(target) && Regex.Matches(tree,@"(?m)^(?:Text\b|\d+ (?:DataItem|Hyperlink|ListItem) )").Count<3;i++){
                await Task.Delay(400,token);tree=await Task.Run(()=>Desktop.Inspect(target,token),token);
            }
            string lines=brain.Online==null?await Desktop.ReadPage(target,token):"";
            job.Read(target,Desktop.Name(target),lines==""?tree:lines,DraftEvidence.Filter,q);
            if(WholeJob.Cheapest(q,lines) is {} cheapest){
                string worked="Worked out from the prices: "+cheapest;
                job.Read(-1,"Worked out","Text: "+cheapest);job.Did("read",worked);
                return await Operate(q,target,token,traceId,done:[worked],going:job,first:new("open",app,0,0));
            }
            return await Operate(q,target,token,traceId,going:job,first:new("open",app,0,0));
        }
        if(WholeJob.Parts(q).Select(WholeJob.Sum).FirstOrDefault(s=>s!=null) is {} sum){
            string worked="Worked out "+sum;
            job.Read(-1,"Worked out","Text: "+sum);job.Did("read",worked);
            return await Operate(q,target,token,traceId,done:[worked],going:job,first:WholeJob.WritesIn(q) is {} pad?new("open",pad,0,0):FirstStep(q));
        }
        // The search itself needs no model and no hunt for the right box.
        if(WholeJob.LooksUp(q) is {} words && !Desktop.Sensitive(words)){
            if(Navigate.IsChecked!=true)await Review(q,$"Search Google for “{words}”?","Search",token);
            await TaskCheckpoint(token);RequireReadyToDispatch();State(2,"Acting");Thread(q,$"Searching for “{words}”…");
            string before=target==0?"":Desktop.Name(target);
            new Intent("search",words).Launch(q);
            var found=target;
            for(int i=0;i<60 && !(Desktop.Browser(found) && (found!=target || Desktop.Name(found)!=before));i++){await Task.Delay(150,token);found=Desktop.Target(0);}
            if(!Desktop.Browser(found) || found==target && Desktop.Name(found)==before)return "The search page didn’t open in front, so I stopped.";
            await Task.Delay(1500,token); // The answers come a moment after the window.
            string searched=$"Search Google for “{words}”";
            job.Did("open",searched);job.Worked(found,Desktop.JobApp(found),false);previous=found;
            // The answer is mostly on the search page already. Then the next thing is the app to write in, not another click in the browser.
            if(brain.Online==null && WholeJob.WritesIn(q) is {} writer){
                string shown="";
                for(int i=0;i<6 && shown.Split('\n').Length<12;i++){if(i>0)await Task.Delay(600,token);shown=await Desktop.ReadPage(found,token);}
                if(shown.Split('\n').Length>=12 && WholeJob.Answers(shown,words)){
                    job.Read(found,Desktop.Name(found),shown,DraftEvidence.Filter,words);
                    return await Operate(q,found,token,traceId,done:[searched],going:job,first:new("open",writer,0,0));
                }
            }
            return await Operate(q,found,token,traceId,done:[searched],going:job);
        }
        return await Operate(q,target,token,traceId,going:job,first:FirstStep(q));
    }
    // "Open Paint, draw a red house with a yellow sun and save it as My House". Every drawing goes on the same new canvas.
    async Task<string> PaintingTurn(PaintSketch[] sketches,string q,IntPtr target,CancellationToken token,Action<string> trace){
        cancelKey=cancelKey||RegisterHotKey(handle,2,0x4000,27);
        var saving=WholeJob.Save(q);
        string all=string.Join(", ",sketches.Select(s=>(s.Ink==""?"":s.Ink+" ")+s.Subject));
        if(Navigate.IsChecked!=true)await Review(q,$"Draw {all} in Paint with your mouse{(saving==null?"":" and save it")}?","Draw",token);
        State(2,"Drawing");Thread(q,"Planning the drawing…");
        var drawings=new List<System.Drawing.PointF[][][]>();
        foreach(var sketch in sketches){
            if(sketch.Known.Length>0)drawings.Add(sketch.Known.Select(PaintSketch.Lines).ToArray());
            else if(await Operator.SketchLines(brain,sketch.Subject,token) is {} plan)drawings.Add([plan]);
            else return $"I couldn’t plan a drawing of “{sketch.Subject}”. Try something simpler, like a house, a cat or a star.";
        }
        await TaskCheckpoint(token);
        var paint=await Task.Run(()=>Desktop.NewPaint(q,token),token);
        string note="";
        using(await ClearView.Begin(this,paint,token)){
            await Desktop.ReadyForRequest(token);
            for(int i=0;i<sketches.Length;i++){
                await TaskCheckpoint(token);
                Thread(q,$"Drawing {sketches[i].Subject} · {i+1} of {sketches.Length}");
                // After the first one it is a picture with something in it, so the next one looks for an empty place.
                var sketch=sketches[i] with{Here=i>0,Size=sketches.Length>1 && i==0?Math.Min(sketches[i].Size,.6):sketches[i].Size};
                string said=await Task.Run(()=>Desktop.DrawInPaint(paint,sketch,drawings[i],null,RequireReadyToDispatch,trace,token),token);
                if(said.Contains("couldn’t set the color"))note+=$" I couldn’t set the color to {sketch.Ink}.";
            }
        }
        string drawn=$"I drew {all} in a new Paint canvas.{note}";
        if(saving==null)return drawn+" It isn’t saved.";
        if(saving.Name=="")saving=saving with{Name=char.ToUpper(sketches[0].Subject[0])+sketches[0].Subject[1..]};
        var kept=await SaveStep(q,saving,paint,"Saving",token);
        return drawn+" "+(kept.Saved?kept.Text:"It isn’t saved. "+kept.Text);
    }
}
