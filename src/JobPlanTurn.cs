using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

// A loose request becomes plain steps with one short question to the model, and code carries them out. See JobPlan.
public partial class Popup
{
    /// <summary>Null means "not mine, carry on". Then nothing was changed.</summary>
    async Task<string?> PlanTurn(string q,IntPtr target,CancellationToken token,int traceId)
    {
        // Not with an online model: the text of the open windows would leave the PC without a question.
        if(!LongerJobs.On || brain.Online!=null || !JobPlan.Maybe(q))return null;
        if(WholeJob.ForLater(q))return LaterJob;
        cancelKey=cancelKey||RegisterHotKey(handle,2,0x4000,27);
        State(2,"Looking");Thread(q,"Working out the steps…");
        var seen=await Task.Run(()=>Desktop.PlanWindows(target),token).WaitAsync(TimeSpan.FromSeconds(12),token);
        var front=seen.FirstOrDefault(w=>w.Window==target);
        const int most=3000;
        async Task<string> Words((IntPtr Window,string Title,string Kind,string Text) w,int limit)=>
            w.Kind=="web page"?Regex.Replace(await Desktop.ReadPage(w.Window,token),"(?m)^Text: ","") is var page && page.Length>limit?page[..limit]:page:w.Text.Length>limit?w.Text[..limit]:w.Text;
        bool cut=front.Text?.Length>most;
        string[] boxes=front.Kind=="web page" || front.Kind=="program" && Regex.IsMatch(q,@"\b(?:form|fill|details|sign me|put me|book)\b",RegexOptions.IgnoreCase)?await Task.Run(()=>Desktop.EmptyBoxes(target,q),token):[];
        var texts=new List<string>();
        async Task<object> Shown((IntPtr Window,string Title,string Kind,string Text) w,bool first){
            string text=await Words(w,first?most:1200);if(text!="")texts.Add(text);texts.Add(w.Title);
            return first && boxes.Length>0?new{title=w.Title,kind=w.Kind,text,emptyBoxes=boxes}:text!=""?new{title=w.Title,kind=w.Kind,text}:(object)new{title=w.Title,kind=w.Kind};
        }
        object? shownFront=front.Window==0?null:front.Kind=="folder"?new{title=front.Title,kind="folder",files=await Inside(target)}:await Shown(front,true);
        var others=new List<object>();
        // Two windows with the same name can't be told apart in an answer.
        foreach(var w in seen.Where(w=>w.Window!=target && w.Title!="").DistinctBy(w=>w.Title).Take(5))
            others.Add(w.Kind=="web page"?new{title=w.Title,kind=w.Kind}:await Shown(w,false));
        string prompt=JsonSerializer.Serialize(new{request=q,windowInFront=shownFront??"none",openWindows=others},new JsonSerializerOptions{Encoder=System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping});
        var facts=new JobPlan.Seen([..seen.Where(w=>w.Title!="").Select(w=>w.Title).Distinct()],[..texts],boxes,front.Kind??"");
        PlainStep[] steps=[];string why="",answer="";string? doubt=null;
        for(int turn=0;turn<2;turn++){
            State(2,"Thinking");
            answer=await brain.PlainSteps(JobPlan.Rules,turn==0?prompt:prompt+"\nYour last answer can't be used: "+why+" Correct it.",token,q);
            token.ThrowIfCancellationRequested();
            (steps,why)=JobPlan.Read(answer,q,facts);
            Flow(traceId,"plain steps "+(why!=""?"not used: "+Regex.Replace(why,"“[^”]*”","…"):string.Join("+",steps.Select(s=>s.Do))));
            doubt=JobPlan.Doubt(why)??doubt;
            if(why=="")break;
        }
        // The choice of files failed for another reason, and the request leaves some out.
        if(steps.Length==0 && why!="")doubt??=JobPlan.Leaves(answer,q,front.Title??"");
        // Another way would lose the same condition, only without anyone noticing.
        if(steps.Length==0 && doubt!=null)return doubt;
        // An answer from half of a text would look complete and be wrong.
        if(steps.Length==0 || cut && steps.Any(s=>s.Do is "note" or "line" or "append"))return null;
        if(steps.Any(JobPlan.Edits) && front.Kind!="text file")return null;
        return await PlainWork(q,target,front.Title??"",steps,seen,token);
    }

    // Only how many of each kind there are. The names of files are nobody's orders.
    async Task<string> Inside(nint window)
    {
        try{return await DirectTurns.Sta(()=>{
            if(explorer.Views().FirstOrDefault(v=>v.Window==window) is not {Folder:not ""} view || ExplorerJobs.Barred(view.Folder)!=null)return "";
            var names=new System.IO.DirectoryInfo(view.Folder).EnumerateFiles("*",new System.IO.EnumerationOptions{IgnoreInaccessible=true}).Take(3000).Select(f=>f.Extension.TrimStart('.').ToLowerInvariant()).ToArray();
            return string.Join(", ",names.GroupBy(e=>FileRequest.Kinds.Where(k=>k.Kind!="folder").FirstOrDefault(k=>k.Files.Split(' ').Contains("."+e)).Kind??"other").OrderByDescending(g=>g.Count()).Take(6).Select(g=>$"{g.Count()} {g.Key}"));
        }).WaitAsync(TimeSpan.FromSeconds(4));}
        catch(Exception e)when(e is TimeoutException or System.Runtime.InteropServices.COMException or System.IO.IOException or UnauthorizedAccessException or InvalidCastException or Microsoft.CSharp.RuntimeBinder.RuntimeBinderException){return "";}
    }

    async Task<string> PlainWork(string q,IntPtr target,string title,PlainStep[] steps,(IntPtr Window,string Title,string Kind,string Text)[] seen,CancellationToken token)
    {
        // The words of other windows are in this. They stay out of the next request to a model.
        windowsPrivate=true;
        var files=new PlainFiles(explorer,target,q,DateTime.Now);
        // The question names the note that was found, not the words that were said: "plan" can be "house plan".
        steps=[..steps.Select(s=>s.Do=="append" && files.Closed(s.Name).File is {} found?s with{Name=System.IO.Path.GetFileNameWithoutExtension(found)}:s)];
        // "Marta" for "Maria" would be another person. So the question shows what changes.
        string Tell(PlainStep s){
            string now=seen.FirstOrDefault(w=>w.Window==target).Text??"";
            string[] odd=s.Do=="spell"?[..JobText.Spelled(now,s.Text).Select(c=>now.Substring(c.Start,c.Length)).Distinct()]:[];
            return JobPlan.Tell(s)+(odd.Length>0?", instead of "+string.Join(", ",odd.Take(6).Select(w=>"“"+w+"”"))+(odd.Length>6?$" and {odd.Length-6} more":""):"");
        }
        bool edits=steps.Any(JobPlan.Edits),
            // A document that has a file. Everyone who asks for a change in it means the file.
            saves=edits && Desktop.Saves(target) && !Regex.IsMatch(title,@"^\*?(?:Untitled|Document\d*)\b",RegexOptions.IgnoreCase) && !Regex.IsMatch(q,@"\b(?:don['’]?t|do not|without) sav(?:e|ing)\b",RegexOptions.IgnoreCase);
        string plan=string.Join("\n",steps.Select((s,i)=>(steps.Length>1?$"{i+1}. ":"")+Tell(s)))+(saves?"\nThen I save it.":"");
        // One question before a document of the person changes. What only makes something new, or can be put back with one word, needs none.
        // What closes is named one by one, and everything with unsaved words stays.
        var closing=steps.Any(s=>s.Do=="close")?await Task.Run(()=>Desktop.PlanClose([..steps.Where(s=>s.Do=="close").SelectMany(s=>s.Titles)],q),token):default;
        if(closing.Go is {Length:0} && steps.Length==1)return "There is nothing else open that I could close safely.";
        if(closing.Go is {Length:>0})plan=string.Join("\n",new[]{steps.Length>1?plan:"",$"Close {string.Join(", ",closing.Go.Select(w=>"“"+w.Name+"”"))}?{(closing.Go.Any(w=>w.Browser)?" The browser closes with all its tabs.":"")}",$"{string.Join(", ",closing.Stay.Take(6).Select(n=>"“"+Short(n)+"”"))} {(closing.Stay.Length==1?"stays":"stay")} open."}.Where(l=>l!=""));
        if(edits || closing.Go!=null || steps.Any(s=>s.Do=="append") || steps.Any(JobPlan.Delicate) || Navigate.IsChecked!=true)await AskInJob(q,plan+(closing.Go!=null && steps.Length==1?"":"\n\nIs that right?"),"Allow job",token);
        else{Thread(q,plan);await System.Windows.Threading.Dispatcher.Yield(System.Windows.Threading.DispatcherPriority.Background);}
        UndoLog.Begin(TaskHistoryRules.Keep(q).Text);
        string said="";string? before=null;
        if(saves)try{before=(await Task.Run(()=>Desktop.ReadTextSpot(target),token).WaitAsync(TimeSpan.FromSeconds(4),token))?.Text;}
            catch(Exception e)when(e is TimeoutException or System.Windows.Automation.ElementNotAvailableException or System.Runtime.InteropServices.COMException or InvalidOperationException && e is not OperationCanceledException){}
        string Stop(string why,int at)=>(said+why+(at+1<steps.Length || saves?" I stopped there.":"")).Trim();
        for(int i=0;i<steps.Length;i++){
            await TaskCheckpoint(token);RequireReadyToDispatch();State(2,"Acting");
            var s=steps[i];
            if(steps.Length>1)Thread($"Step {i+1} of {steps.Length}",JobPlan.Tell(s));
            switch(s.Do){
                case "line" or "replace" or "sort" or "remove" or "spell":{
                    var (done,text)=await PlainEdit(s,target,token);
                    if(!done)return Stop(text,i);
                    said+=text+" ";break;}
                case "append":{
                    var (file,why)=files.Closed(s.Name);
                    if(file==null)return Stop(why,i);
                    // What is open may hold words that the file doesn't have yet.
                    if(await Task.Run(()=>Desktop.ShownIn(System.IO.Path.GetFileNameWithoutExtension(file)),token))return Stop($"“{System.IO.Path.GetFileNameWithoutExtension(file)}” is open. Click into it, then ask again.",i);
                    try{
                        var back=PlainFiles.Append(file,s.Text);
                        UndoLog.Add(new("setting","added a line to a note"){Back=ct=>Task.Run(()=>{try{return back();}catch(Exception e)when(e is System.IO.IOException or UnauthorizedAccessException){return "Windows did not let me write to it";}},ct)});
                    }catch(Exception e)when(e is System.IO.IOException or UnauthorizedAccessException){return Stop($"Windows did not let me write to “{System.IO.Path.GetFileName(file)}”. Nothing was changed.",i);}
                    said+=$"I added “{s.Text}” to “{System.IO.Path.GetFileNameWithoutExtension(file)}”. ";break;}
                case "close":{
                    var gone=new List<string>();var left=new List<string>();
                    foreach(var w in closing.Go??[]){
                        await TaskCheckpoint(token);RequireReadyToDispatch();
                        string text=(await Task.Run(()=>Desktop.ApplyNamed(new("close",w.Name),w,token,RequireReadyToDispatch),token)).Reply;
                        (text.StartsWith("Closed")?gone:left).Add(w.Name);
                    }
                    said+=(gone.Count>0?$"I closed {string.Join(", ",gone)}. ":"")+(left.Count>0?$"{string.Join(", ",left)} {(left.Count==1?"wants":"want")} an answer from you, so {(left.Count==1?"it is":"they are")} still open. ":"")+$"{string.Join(", ",(closing.Stay??[]).Take(4).Select(n=>"“"+Short(n)+"”"))} {(closing.Stay?.Length==1?"is":"are")} still open. ";break;}
                case "form":{
                    using var view=await ClearView.Begin(this,target,token);
                    var filled=new List<string>();
                    string? stopped=await Task.Run(()=>Desktop.FillBoxes(target,s.Fields,RequireReadyToDispatch,token,filled.Add),token);
                    if(stopped!=null)return Stop((filled.Count>0?$"I filled in {string.Join(", ",filled)}. ":"")+stopped,i);
                    var empty=await Task.Run(()=>Desktop.EmptyBoxes(target,q),token);
                    said+=$"I filled in {string.Join(", ",s.Fields.Select(f=>f.Box))}.{(empty.Length>0?$" Still empty: {string.Join(", ",empty.Take(6))}.":"")} I didn’t send it. ";break;}
                case "size":{
                    if(WindowsSettings.Parse("open text size settings",false) is not {} page)return Stop("This Windows has no page for the text size.",i);
                    windows.OpenPage(page.Page.Uri);nint settings=0;
                    for(int wait=0;wait<80 && settings==0;wait++){await Task.Delay(100,token);var now=Desktop.Target(0);if(now!=0 && Desktop.InSettings(now))settings=now;}
                    if(settings==0)return Stop("Settings didn’t open in front.",i);
                    var (was,now2,why)=await Task.Run(()=>Desktop.TextScale(settings,n=>n+(s.Bigger?25:-25),RequireReadyToDispatch,token),token);
                    if(why!=null)return Stop(why,i);
                    if(was==now2){said+=$"The text of Windows is already as {(s.Bigger?"big":"small")} as it gets. ";break;}
                    UndoLog.Add(new("setting","changed the text size",Before:was+"",After:now2+""){Back=async ct=>{
                        windows.OpenPage(page.Page.Uri);nint again=0;
                        for(int wait=0;wait<80 && again==0;wait++){await Task.Delay(100,ct);var h=Desktop.Target(0);if(h!=0 && Desktop.InSettings(h))again=h;}
                        return again==0?"Settings didn’t open":(await Task.Run(()=>Desktop.TextScale(again,_=>was,()=>{},ct),ct)).Why?.TrimEnd('.');
                    }});
                    said+=$"The text of Windows is {now2}% now. It was {was}%. ";break;}
                case "beside":{
                    nint Find(string name)=>seen.FirstOrDefault(w=>w.Title==name).Window;
                    Action back=()=>{};string? why=await Task.Run(()=>{string? w=Desktop.Beside(Find(s.First),Find(s.Second),RequireReadyToDispatch,token,out var undo);back=undo;return w;},token);
                    UndoLog.Add(new("setting","moved two windows"){Back=ct=>Task.Run(()=>{back();return (string?)null;},ct)});
                    if(why!=null)return Stop(why,i);
                    said+=$"“{Short(s.First)}” is on the left and “{Short(s.Second)}” on the right. ";break;}
                default:{
                    DirectStep Look()=>s.Do switch{"note"=>files.Note(s.Name,s.Place,s.Text),"sign"=>files.Sign(s),"picture"=>files.Picture(s,title),"cut"=>files.Cut(s,title),"files"=>files.Carry(s),
                        _=>JobPlan.Compare(Text(s.First),Text(s.Second),s.Keep) is {Length:>0} lines?files.Note(s.Name,s.Place,string.Join("\n",lines)):DirectStep.Say("There is nothing to write: no line fits that.")};
                    string Text(string name)=>seen.FirstOrDefault(w=>w.Title==name).Text??"";
                    var step=await Safely(Look,token);
                    for(int asked=0;asked<3 && step.Reply==null && step.Question!=null && (step.Yes!=null || step.Run!=null);asked++){
                        await AskInJob(q,step.Question,"Allow step",token);
                        step=step.Yes!=null?await Safely(step.Yes,token):step with{Question=null};
                    }
                    // More files than a person has in mind at a glance. "Undo" helps only those who know what moved.
                    if(s.Do=="files" && step.Run!=null && files.Count>10 && Navigate.IsChecked==true)await AskInJob(q,step.Summary is {Length:>0} much?much:$"{JobPlan.Tell(s)}: {files.Count} files. Go on?","Allow step",token);
                    if(step.Run==null)return Stop(step.Reply??step.Question??"I couldn’t tell what this step means.",i);
                    var report=await DirectWork(step,token);
                    if(!report.Complete)return Stop(report.Text,i);
                    said+=report.Text+" ";break;}
            }
        }
        if(saves){
            var kept=await SaveStep(q,new("","",true),target,"Saving",token);
            if(kept.Saved)SavesAgain(target,before);
            said+=kept.Saved?kept.Text:"It isn’t saved. "+kept.Text;
        }
        // The new thing comes into view, as it would when a person makes it.
        else if(files.Made!="" && steps[^1].Do is "note" or "sign" or "picture" or "cut" or "compare"){
            await TaskCheckpoint(token);RequireReadyToDispatch();
            try{await DirectTurns.Sta(()=>explorer.OpenFile(files.Made)).WaitAsync(TimeSpan.FromSeconds(6),token);}
            catch(Exception e)when(e is TimeoutException or System.ComponentModel.Win32Exception or System.IO.IOException or InvalidOperationException && e is not OperationCanceledException){}
        }
        return said.Trim();
    }
    static string Short(string name){name=Regex.Replace(name,@" - (?:Google Chrome|Microsoft.? Edge|Notepad|Mozilla Firefox)$","");return name.Length>120?name[..120]+"…":name;}

    async Task<(bool Done,string Text)> PlainEdit(PlainStep s,IntPtr target,CancellationToken token)
    {
        Desktop.TextSpot? spot=null;
        // The question was in front a moment ago.
        for(int i=0;i<5 && spot==null;i++){
            try{spot=await Task.Run(()=>Desktop.ReadTextSpot(target),token).WaitAsync(TimeSpan.FromSeconds(4),token);}
            catch(Exception e)when(e is TimeoutException or System.Windows.Automation.ElementNotAvailableException or System.Runtime.InteropServices.COMException or InvalidOperationException && e is not OperationCanceledException){}
            if(spot==null)await Task.Delay(200,token);
        }
        if(spot==null)return (false,"I can’t change the text in this window. Click into it, then ask again.");
        if(spot.Refuse!=null)return (false,spot.Refuse);
        EditPlan? plan;
        if(s.Do=="replace"){
            var changes=JobPlan.Changes(spot.Text,s.From,s.To,s.ButTitle);
            if(changes.Length==0)return (false,$"I can’t find “{s.From}” in the text, so I changed nothing.");
            plan=new(spot.Text,changes,changes[0].Start,changes[0].Length,$"I changed “{s.From}” to “{s.To}” {(changes.Length==1?"once":changes.Length+" times")}{(s.ButTitle?". The title is as it was":"")}.");
        }
        else if(s.Do is "sort" or "remove" or "spell"){
            string why="";
            var changes=s.Do switch{"sort"=>JobText.Sorted(spot.Text,s.Keep=="number",s.Bigger,out why),"remove"=>JobText.Removed(spot.Text,s.Text,out why),_=>JobText.Spelled(spot.Text,s.Text)};
            if(changes==null)return (false,why);
            if(changes.Length==0)return (true,s.Do=="sort"?"The lines are in that order already.":$"“{s.Text}” is written the same way everywhere, so there was nothing to fix.");
            string wrong=string.Join(", ",changes.Select(c=>spot.Text.Substring(c.Start,c.Length)).Distinct().Take(4).Select(w=>"“"+w+"”"));
            plan=new(spot.Text,changes,changes[0].Start,0,s.Do switch{"sort"=>JobPlan.Tell(s).Replace("Sort","I sorted")+".","remove"=>$"I took out “{Short(string.Concat(changes.Select(c=>spot.Text.Substring(c.Start,c.Length))).Trim())}”.",_=>$"I corrected {changes.Length} {(changes.Length==1?"place":"places")}: {wrong} is “{s.Text}” now."});
        }
        else plan=TextEdit.Plan(new(EditAct.Add,new("line"),To:s.Text),spot.Text,spot.Start,spot.Length,null);
        if(plan==null || plan.Refuse!=null)return (false,plan?.Refuse??"I can’t add a line here.");
        string done=await Task.Run(()=>Desktop.EditText(spot,plan,token,RequireReadyToDispatch),token);
        return (done==plan.Done,done);
    }
}
