using System;
using System.Collections.Generic;
using System.Linq;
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
    /// <summary>A step the person did not name. Null when it may be done now, or why not.</summary>
    async Task<string?> AllowJobStep(string goal,IntPtr h,string act,string value,string desc,string step,List<string> pressed,LongTask job,CancellationToken token,int traceId){
        var (answer,why)=await Task.Run(()=>Desktop.JudgeJobStep(h,act,value,desc),token);
        if(answer==Desktop.JobStep.Leave)return "Stopped · "+why;
        if(act is not ("scroll" or "switch")){
            var facts=await Task.Run(()=>Desktop.Facts(h,act,value),token);
            var found=SecondCheck.Examine(goal,facts,pressed,recent,askedOverSound);
            // What the person said not to do stays undone, whatever was allowed.
            if(found.Look==SecondCheck.Look.Stop)return found.Text;
            // That a step was not named is what the one question is about. Every other doubt is asked by itself.
            if(found.Look==SecondCheck.Look.Ask && found.Why is not ("untraced" or "inferred") &&
                // "The details from my note in Notepad": Notepad is where the words come from, not where they go.
                !(found.Why=="app" && (act=="click" || job.Notes.Count>0)))answer=Desktop.JobStep.Ask;
            Flow(traceId,$"job step {act} {answer} {why} {found.Why}");
            // Nobody named it, and it does more than show something. One yes for ordinary steps doesn't cover that.
            if(act=="click" && found.Look!=SecondCheck.Look.Fine && (WholeJob.Acts(facts.Target) || facts.Kind is "CheckBox" or "RadioButton" || facts.Kind=="Button" && Desktop.InSettings(h)))answer=Desktop.JobStep.Ask;
            if(act=="click")pressed.Add(facts.Target);
        }
        if(act=="type" && job.Unseen(value,goal) is {} number){desc=$"I haven’t seen “{number}” in any window of this job. Type it anyway";answer=Desktop.JobStep.Ask;}
        token.ThrowIfCancellationRequested();
        long asked=job.Now;
        if(answer==Desktop.JobStep.Ask){await AskInJob(goal,step+"\n\n"+desc+"?","Allow step",token);job.Waited(asked);}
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
        string said="";
        for(int i=0;i<parts.Length;i++){
            await TaskCheckpoint(token);
            string? done=await EditTurn(parts[i],false,target,token);
            string? now=await Text();
            if(done==null || now==null || now==text)return (said+(done??$"I can’t tell how to do this part: “{parts[i]}”.")+(i+1<parts.Length || WholeJob.Save(q)!=null?" I stopped there.":"")).Trim();
            said+=done+" ";text=now;
        }
        if(WholeJob.Save(q) is not {} saving)return said.Trim();
        if(Navigate.IsChecked!=true)await Review(q,saving.Name==""?"Save it?":$"Save it as “{saving.Name}”?","Save",token);
        var kept=await SaveStep(q,saving,target,"Saving",token);
        return said+(kept.Saved?kept.Text:"It isn’t saved. "+kept.Text);
    }
    async Task<(bool Saved,string Text)> SaveStep(string goal,WholeJob.Saving saving,IntPtr h,string step,CancellationToken token){
        await TaskCheckpoint(token);RequireReadyToDispatch();
        State(2,"Acting");Thread(step,saving.Name==""?"Saving…":$"Saving it as “{saving.Name}”…");
        using var view=await ClearView.Begin(this,h,token);
        return await Task.Run(()=>Desktop.SaveNow(h,saving.Name,saving.Place,RequireReadyToDispatch,token),token);
    }
    /// <summary>Does what needs no planning first: the Settings page, the app to open, and reading what the request points at.</summary>
    async Task<string> WholeTurn(string q,IntPtr target,CancellationToken token,int traceId){
        var job=new LongTask();
        // "With the details from my note in Notepad": the window that was named is read, and stays where it is.
        foreach(var (window,title,text) in await Task.Run(()=>Desktop.NamedNotes(q,target),token)){
            string lines=string.Join("\n",text.Split('\n').Select(l=>l.Trim()).Where(l=>l!="").Select(l=>"Text: "+l));
            job.Read(window,title,lines,DraftEvidence.Filter,q);job.Notes.Add(lines);
        }
        if(WholeJob.SettingsPath(q) is {} path && WindowsSettings.Find(path) is {} page){
            await TaskCheckpoint(token);RequireReadyToDispatch();State(2,"Acting");Thread(q,"Opening "+page.Title+" in Settings…");
            windows.OpenPage(page.Uri);
            var front=target;
            for(int i=0;i<80 && !(front!=0 && Desktop.InSettings(front));i++){await Task.Delay(100,token);front=Desktop.Target(0);}
            if(front==0 || !Desktop.InSettings(front))return "Settings didn’t open in front, so I stopped.";
            await Task.Delay(900,token); // The page fills in a moment after the window.
            string did=$"Open the “{page.Title}” page in Settings";job.Did("open",did);previous=front;
            return await Operate(q,front,token,traceId,done:[did],going:job);
        }
        if(WholeJob.OpensAfterReading(q) is {} next && target!=0 && PartApp(next) is {} app){
            Thread(q,"Reading "+Desktop.DisplayLabel(target)+"…");
            string tree=await Task.Run(()=>Desktop.Inspect(target,token),token);
            job.Read(target,Desktop.Name(target),tree,DraftEvidence.Filter,q);
            return await Operate(q,target,token,traceId,going:job,first:new("open",app,0,0));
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
