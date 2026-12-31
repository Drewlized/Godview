using DrewOrbit;

int passed=0;
void Check(bool ok,string name){if(!ok)throw new Exception("FAIL "+name);passed++;}
void Has(string? got,string want,string name)=>Check(got?.Contains(want)==true,$"{name}: got “{got}”, not “{want}”");
void Is<T>(T got,T want,string name)=>Check(EqualityComparer<T>.Default.Equals(got,want),$"{name}: got “{got}”, not “{want}”");
ShownStep Press(string n)=>new(JobDo.Press,"excel","Excel","Button",n);
ShownStep Fill(string n)=>new(JobDo.Fill,"excel","Excel","Edit",n);
JobRecorder.Draft Draft(params ShownStep[] s)=>new(s.ToList(),s.Select((x,i)=>(x,i)).Where(p=>p.x.Do==JobDo.Fill).ToDictionary(p=>p.i,_=>"March"),0);
string? last=null;
Popup New(){
    if(last!=null)Directory.Delete(last,true);
    Popup.Folder=last=Directory.CreateTempSubdirectory("show-once").FullName;JobHands.Did.Clear();JobHands.Fields.Clear();JobHands.Risky=_=>false;JobHands.Taken=false;JobWatch.Refuse=false;JobHands.Window=JobWindow.Ready;JobNameWindow.Last=null;
    return new();
}
async Task<Popup> Taught(params ShownStep[] steps){
    var p=New();JobWatch.Next=()=>Draft(steps);
    await p.Turn("watch me do this");await p.Turn("done");await p.Turn("report");
    return p;
}

{ // Show, name, repeat
    var p=New();JobWatch.Next=()=>Draft(Press("Refresh"),Fill("Month"));
    Has(await p.Turn("Watch me do this"),"I’m watching","start");
    Check(p.Watching && JobSign.Last!.InSight && p.Listening,"the sign is there while it watches");
    Is(await p.Turn("open chrome"),"","other words do nothing");Check(p.Watching,"and don't end it");
    Has(await p.Turn("look away"),"not looking","look away");Is(JobWatch.Last!.State,"Not looking","it looks away");
    await p.Turn("keep watching");Is(JobWatch.Last!.State,"Watching","it looks again");
    var asked=await p.Turn("I'm done");Has(asked,"I saw 2 steps","done");Has(asked,"What should I call","asks for a name");
    Check(!p.Watching && JobSign.Last!.Closed && JobWatch.Last.Ended,"watching and the sign end together");
    Is(p.voice.Said[^1].Contains('\n'),false,"the list is not spoken");Check(p.Store.List().Count==0,"nothing is saved before the name");
    Has(await p.Turn("Report."),"Should I keep those words","asks about the words");
    Check(p.Store.Find("report")!.Steps[1].Words==null,"typed words are not saved before the answer");
    Has(await p.Turn("yes"),"“keep them” or “ask me”","yes is no answer to this question");
    Has(await p.Turn("ask me"),"ask you each time","ask");Check(p.Store.Find("report")!.Steps[1].Words==null,"typed words are dropped");
    Has(await p.Turn("do my report job"),"what should I put in","asks for the words");Is(p.Waiting,"Run Fill","waits");Is(string.Join("|",JobHands.Did),"Press Refresh","first step");
    Has(await p.Turn("April 2026."),"I did all 2 steps","finished");Is(JobHands.Did[^1],"Fill Month=April 2026","the answer is typed without the added period");
    Check(p.Flows.All(f=>!f.Contains("April") && !f.Contains("Refresh") && !f.Contains("report")),"nothing of a job in the log: "+string.Join("|",p.Flows));
    Is(p.Waiting,"","no question left");Check(!p.Listening,"listening as usual again");
    Is(await p.Turn("what's the weather"),null,"other requests go on");
}
{ // Keep the words, list, show, rename, delete
    var p=await Taught(Fill("Month"));
    Has(await p.Turn("keep them"),"every time","keep");Is(p.Store.Find("report")!.Steps[0].Words,"March","kept");
    Has(await p.Turn("do my report job"),"I did the one step","runs without a question");
    Has(await p.Turn("what jobs do you know"),"I know 1 job: “report”","list");
    Has(await p.Turn("show my report job"),"Month","show");Is(JobsWindow.Chosen,p.Store.Find("report")!.Id,"opens the window on it");
    Has(await p.Turn("rename my report job to weekly numbers"),"now called","rename");
    Has(await p.Turn("do my sales job"),"I don’t know a job called","unknown");
    Has(await p.Turn("delete my weekly numbers job"),"can’t be brought back","asks before deleting");Check(p.Store.List().Count==1,"not deleted yet");
    Has(await p.Turn("no"),"kept","no keeps it");await p.Turn("delete my weekly numbers job");Is(await p.Turn("what time is it"),null,"another request");
    Is(await p.Turn("yes"),null,"a later yes means nothing");Check(p.Store.List().Count==1,"still there");
    await p.Turn("delete my weekly numbers job");p.Clock+=46000;Is(await p.Turn("yes"),null,"a late yes means nothing");
    await p.Turn("delete my weekly numbers job");Has(await p.Turn("yes"),"deleted","yes deletes");Check(p.Store.List().Count==0,"gone");
}
{ // A step that asks
    var p=await Taught(Press("Refresh"),Press("Send"),Press("Close"));JobHands.Risky=s=>s.Name=="Send";
    Has(await p.Turn("do my report job"),"Send","asks");Is(p.Waiting,"Run Approve","waits");Is(JobHands.Did.Count,1,"not sent");
    Has(await p.Turn("no"),"stopped before step 2","no stops");Is(await p.Turn("yes"),null,"a later yes");Is(JobHands.Did.Count,1,"still not sent");
    await p.Turn("do my report job");p.Clock+=46000;Is(await p.Turn("yes"),null,"a late yes");Is(JobHands.Did.Count,2,"not sent after the time ran out");
    await p.Turn("do my report job");Has(await p.Turn("yes"),"I did all 3 steps","yes");Is(string.Join("|",JobHands.Did.TakeLast(3)),"Press Refresh|Press Send|Press Close","each once");
    await p.Turn("do my report job");Is(p.Waiting,"Run Approve","asks again the next time");
    p.Navigate.IsChecked=false;int before=JobHands.Did.Count;p.Allow=false;
    try{await p.Turn("yes");Check(false,"must not go on");}catch(OperationCanceledException){}
    Is(p.Reviews[^1].Split(':')[0],"Allow step","automatic actions off meanwhile: only the button allows it");Is(JobHands.Did.Count,before,"not sent");
}
{ // The same job for other files
    string root=Directory.CreateTempSubdirectory("show-once-files").FullName,inbox=Path.Combine(root,"Scans"),to=Path.Combine(root,"Invoices");Directory.CreateDirectory(inbox);Directory.CreateDirectory(to);
    string At(string n)=>Path.Combine(inbox,n);void Put(params string[] all){foreach(string n in all)File.WriteAllText(At(n),n);}
    string There()=>string.Join("|",Directory.GetFiles(to).Select(Path.GetFileName).Order(StringComparer.Ordinal));
    ShownStep Of(FileStep f)=>new(JobDo.File,"explorer","File Explorer",File:f);
    ShownStep[] steps=[Of(new("rename",1,inbox,"","scan {1}","{1^} invoice")),Of(new("move",1,inbox,to))];
    var p=New();JobHands.Files=p.explorer;p.previous=7;JobWatch.Next=()=>Draft(steps);
    void Pick(params string[] n)=>p.explorer.Open=[new(7,inbox,"Scans",n.Select(At).ToArray())];
    await p.Turn("watch me do this");await p.Turn("done");Has(await p.Turn("invoice"),"Select another file","says how to use it");
    Put("scan_jones.pdf","scan_lee.pdf","scan_kim.pdf","scan_smith_a.pdf","scan_smith_b.pdf","scan_ana.pdf","letter.pdf","scan_bo.pdf");
    Pick("scan_jones.pdf","scan_lee.pdf");
    Has(await p.Turn("do the same for these five"),"You said 5, but 2 files are selected","the number has to fit");Is(There(),"","nothing done");
    Has(await p.Turn("do the same for these two"),"for all 2: “scan_jones.pdf”, “scan_lee.pdf”","two files");Is(There(),"Jones invoice.pdf|Lee invoice.pdf","renamed and moved");Is(DirectTurns.Done.Count,4,"undo hears of every change");
    Pick();Has(await p.Turn("Do that with the Kim file."),"I did all 2 steps of “invoice” for “scan_kim.pdf”","by name");Check(File.Exists(Path.Combine(to,"Kim invoice.pdf")),"it is there");
    Has(await p.Turn("do that with the Smith file"),"2 files fit “Smith”","two fit: it stops");Has(await p.Turn("do that with the Peter file"),"no file with “Peter”","none fits");Has(await p.Turn("do my invoice job"),"needs a file","no file chosen");
    Pick("scan_ana.pdf");Has(await p.Turn("do my invoice job"),"for “scan_ana.pdf”","the one that is selected");
    Pick("scan_bo.pdf","letter.pdf");Has(await p.Turn("do my invoice job"),"2 files are selected","two are not one");Has(await p.Turn("do my invoice job for these"),"2 of 2, “letter.pdf”. Step 1 of 2: what should I call","only the odd one asks");Is(p.Waiting,"Run Fill","waits");
    Has(await p.Turn("Otto letter"),"for all 2","and goes on");Check(File.Exists(Path.Combine(to,"Otto letter.pdf")) && File.Exists(Path.Combine(to,"Bo invoice.pdf")),There());
    Put("scan_jones.pdf","scan_mo.pdf");Pick("scan_jones.pdf","scan_mo.pdf");Has(await p.Turn("do my invoice job for these two"),"1 of 2, “scan_jones.pdf”. Step 2 of 2","a name that is taken stops it");Check(File.Exists(At("Jones invoice.pdf")) && File.Exists(At("scan_mo.pdf")),"nothing is overwritten, and the next one waits");
    Has(await p.Turn("no"),"0 of 2 are done","no ends all of them");Is(await p.Turn("continue"),null,"nothing left");Check(File.Exists(At("scan_mo.pdf")),"untouched");
    Is(await p.Turn("what time is it"),null,"something else");Is(await p.Turn("do the same for these two"),null,"“the same” now means something else");
    p.Navigate.IsChecked=false;p.Allow=false;Pick("scan_mo.pdf");try{await p.Turn("do my invoice job for this file");}catch(OperationCanceledException){}Has(p.Reviews[^1],"“scan_mo.pdf”","automatic actions off: the card names the file");Check(File.Exists(At("scan_mo.pdf")),"and waits for its button");
    p.Navigate.IsChecked=true;JobWatch.Next=()=>Draft(Of(new("recycle",1,inbox)));await p.Turn("watch me do this");await p.Turn("done");await p.Turn("clean up");Put("a.txt","b.txt");Pick("a.txt","b.txt");
    Has(await p.Turn("do the same for these two"),"“a.txt” to the Recycle Bin?","deleting asks");Has(await p.Turn("yes"),"“b.txt” to the Recycle Bin?","for each file");Check(!File.Exists(At("a.txt")) && File.Exists(At("b.txt")),"one yes, one file");Has(await p.Turn("no"),"1 of 2 are done","no");Check(File.Exists(At("b.txt")),"kept");
    JobWatch.Next=()=>Draft(Of(new("move",1,inbox,to)),Of(new("move",2,inbox,to)));await p.Turn("watch me do this");Has(await p.Turn("done"),"only one file at a time","two different files");Check(p.Store.List().Count==2,"not saved");
    Directory.Delete(to,true);Put("scan_mo.pdf");Pick("scan_mo.pdf");Has(await p.Turn("do my invoice job"),"“Invoices” isn’t there any more","the folder is gone");Directory.Delete(root,true);
}
{ // "Do that again with this other file"
    string root=Directory.CreateTempSubdirectory("show-once-other").FullName,inbox=Path.Combine(root,"Scans"),to=Path.Combine(root,"Invoices");Directory.CreateDirectory(inbox);Directory.CreateDirectory(to);
    string At(string n)=>Path.Combine(inbox,n);foreach(string n in new[]{"scan_ana.pdf","scan_bo.pdf","scan_kim.pdf","scan_lee.pdf"})File.WriteAllText(At(n),n);
    var p=New();JobHands.Files=p.explorer;p.previous=7;void Pick(params string[] full)=>p.explorer.Open=[new(7,inbox,"Scans",full)];
    JobWatch.Next=()=>Draft(new ShownStep(JobDo.File,"explorer","File Explorer",File:new("rename",1,inbox,"","scan {1}","{1^} invoice")));await p.Turn("watch me do this");await p.Turn("done");await p.Turn("invoice");
    Pick(At("scan_ana.pdf"));Has(await p.Turn("do that again with this other file"),"for “scan_ana.pdf”","right after it was shown");
    Pick(At("Ana invoice.pdf"));Has(await p.Turn("now with this other file"),"“Ana invoice.pdf” is the file I just did. Select the other one","the last one is still selected");
    Pick(At("scan_bo.pdf"));Has(await p.Turn("now with this other file"),"for “scan_bo.pdf”","after a wrong choice it is still about the same job");
    Pick();Has(await p.Turn("do it again with another file"),"No file is selected in File Explorer. Select it and ask again.","nothing selected");
    Pick(At("scan_kim.pdf"),At("scan_lee.pdf"));Has(await p.Turn("again with this file"),"You said 1, but 2 files are selected","two are not one");Check(File.Exists(At("scan_kim.pdf")),"nothing done");
    Has(await p.Turn("do that again with these other files"),"for all 2","both");
    Is(await p.Turn("what time is it"),null,"something else");Is(await p.Turn("now with this other file"),null,"later it means nothing");
    // An app that opens the file in its own box.
    string box=JobRules.Box("Open");JobWatch.Next=()=>Draft(Press("June.pdf") with{Role="ListItem",Box=box},Press("Open") with{Box=box},Press("Refresh"));await p.Turn("watch me do this");await p.Turn("done");await p.Turn("viewer");
    JobHands.Did.Clear();Pick(At("Bo invoice.pdf"));Has(await p.Turn("do that again with this other file"),"I did all 3 steps of “viewer” for “Bo invoice.pdf”","it opens that one");Is(string.Join("|",JobHands.Did),"Fill File name:="+At("Bo invoice.pdf")+"|Press Open|Press Refresh","through the field for the name");
    Check(p.Store.Find("viewer")!.Steps[0].Name=="June.pdf","the job itself stays as it was shown");Has(await p.Turn("now with this other file"),"is the file I just did","the same one again");
    Pick(to);Has(await p.Turn("now with this other file"),"not a folder","a folder");
    Directory.Delete(root,true);
}
{ // Another customer has no name yet, and a new name for a button is kept
    var p=await Taught(Fill("Customer"),Press("Show"));await p.Turn("ask me");
    Has(await p.Turn("do the same for another customer"),"what should I put in “Customer”?","it asks who");Has(await p.Turn("Smith"),"I did all 2 steps","and goes on");Is(JobHands.Did[^2],"Fill Customer=Smith","never the word “another”");
    p=await Taught(Press("Sort by name"),Press("Close"));var plain=JobHands.See;
    try{
        JobHands.See=s=>s.Name=="Sort by name"?new(JobSight.Near,"Sort list by name"):plain(s);
        Has(await p.Turn("do my report job"),"I can’t find “Sort by name”. Press “Sort list by name” instead?","a new name");Is(JobHands.Did.Count,0,"nothing pressed yet");
        Has(await p.Turn("no"),"stopped before step 1","no");Is(p.Store.Find("report")!.Steps[0].Name,"Sort by name","nothing changed");
        await p.Turn("do my report job");Has(await p.Turn("yes"),"I’ll remember the new name.","yes");Is(p.Store.Find("report")!.Steps[0].Name,"Sort list by name","kept");
        Has(await p.Turn("do my report job"),"I did all 2 steps","the next time it asks nothing");
    }finally{JobHands.See=plain;}
}
{ // What happened to the files while a job is shown
    string root=Directory.CreateTempSubdirectory("show-once-seen").FullName,a=Path.Combine(root,"a"),b=Path.Combine(root,"b");Directory.CreateDirectory(a);Directory.CreateDirectory(b);
    string In(string folder,string n){string p=Path.Combine(folder,n);return p;}
    var sight=new Sight();
    string Make(string n,string text="words"){string p=In(a,n);File.WriteAllText(p,text+n);sight.Add(p);return p;}
    string Told(IEnumerable<FileStep> all)=>string.Join("|",all.Select(f=>$"{f.How} {f.Item} {Path.GetFileName(f.To)} {f.From}>{f.New}".Replace("  "," ")));
    var began=DateTime.UtcNow.AddSeconds(-5);
    var w=new JobFiles(sight,began);
    string one=Make("scan_smith.txt"),other=Make("notes.txt");
    Is(Told(w.See([other])),"","only selected");Is(Told(w.See([one])),"","another one");
    sight.Move(one,In(a,"Smith invoice.txt"));Is(Told(w.Check()),"rename 1 scan {1}>{1^} invoice","renamed, and the first that something happens to is number 1");Is(Told(w.Check()),"","told once");
    sight.Move(In(a,"Smith invoice.txt"),In(b,"Smith invoice.txt"));Is(Told(w.Check()),"move 1 b >","then moved");
    Is(w.Opened("Smith invoice")?.Item,1,"opened, without its ending");Is(w.Opened("elsewhere"),null,"not a followed file");
    string untouched=Make("other.txt");sight.Move(untouched,In(b,"other.txt"));Is(Told(w.Check()),"","what other programs do to other files is not told");
    // Two at once
    w=new(sight,began);string[] two=[Make("x.txt"),Make("y.txt")];w.See(two);foreach(string p in two)sight.Move(p,In(b,Path.GetFileName(p)));Is(Told(w.Check()),"move 1 b >","two files moved at once are one step");
    // A copy, and a copy with a number
    w=new(sight,began);one=Make("copy me.txt");w.See([one]);string twin=In(b,"copy me.txt");File.Copy(one,twin);File.SetLastWriteTimeUtc(twin,File.GetLastWriteTimeUtc(one));sight.Add(twin);Is(Told(w.See([twin])),"copy 1 b >","copied");
    sight.Move(twin,In(b,"copy me (2).txt"));Is(Told(w.Check()),"rename 1 {1}>{1} (2)","what follows is about the copy");
    // The bin
    w=new(sight,began);one=Make("old.txt");w.See([one]);File.Delete(one);sight.Move(one,@"C:\$Recycle.Bin\S-1\$RABC.txt");Is(Told(w.Check()),"recycle 1 >","deleted");Is(w.Any,false,"no longer followed");
    // Looked away
    w=new(sight,began);one=Make("private.txt");w.See([one]);w.Forget();sight.Move(one,In(b,"private.txt"));Is(Told(w.Check()),"","what happened while looking away isn’t told");
    w=new(sight,began);w.See(Enumerable.Range(0,101).Select(n=>In(a,n+".txt")).ToArray());Is(w.Any,false,"too many are not followed");
    Directory.Delete(root,true);
}
{ // Routines, made by talking
    Popup Fresh(){Desktop.Open.Clear();Popup.Speed=0;return New();}
    const string wish="When I say streaming time, open OBS, Discord and Spotify, put OBS on the left screen, and set the volume to 30.";
    async Task<Popup> Made(string said=wish){var p=Fresh();await p.Turn(said);Has(await p.Turn("yes"),"Saved","saved");return p;}
    var p=Fresh();
    Has(await p.Turn("what routines do I have"),"no routines yet","none yet");
    var back=await p.Turn(wish);Has(back,"When you say “streaming time”, I’ll open OBS, open Discord, open Spotify, put OBS on the left screen and set the volume to 30. Should I save it?","it says all of it back");Has(back,"4. Put OBS on the left screen","as a list");
    Is(p.Waiting,"Save","the question is with the others");Is(p.Store.List().Count,0,"nothing is saved before the yes");Is(p.Did.Count,0,"and nothing runs");
    Has(await p.Turn("no"),"saved nothing","no");Is(p.Store.List().Count,0,"nothing");
    await p.Turn(wish);Has(await p.Turn("Yes."),"Saved. Say “streaming time”","yes");Is(p.Store.List().Count,1,"one");
    Is(await p.Turn("streaming time is fun"),null,"only the name alone");Is(await p.Turn("I said streaming time"),null,"not inside a sentence");Is(p.Did.Count,0,"nothing ran");
    Is(await p.Turn("Streaming time."),"","starts");Has(await p.End(),"“streaming time” is done, all 5 steps.","the end is told once");
    Is(string.Join("|",p.Did),"open OBS|open Discord|open Spotify|put OBS on the left screen|set the volume to 30","every step, the normal way");Is(p.voice.Said.Count(s=>s.Contains("is done")),1,"spoken once");
    Check(p.Flows.All(f=>!f.Contains("OBS") && !f.Contains("streaming")),"nothing of it in the log");
    Has(await p.Turn("what routines do I have?"),"1 routine: “streaming time”","the list");Has(await p.Turn("what does streaming time do"),"open Discord","what it does");
    Has(await p.Turn("what jobs do you know"),"don’t know any jobs","a routine is not a job that was shown");
    // Changing
    Has(await p.Turn("change streaming time"),"What should I change?","change");Has(await p.Turn("remove Discord"),"I’ll open OBS, open Spotify, put","says it back");Is(p.Store.Find("streaming time")!.Steps.Count,5,"not before the yes");
    Has(await p.Turn("no, set the volume to 20"),"set the volume to 20. Should I save that change?","another change instead of a yes");await p.Turn("yes");Is(string.Join("|",p.Store.Find("streaming time")!.Steps.Select(s=>s.Name)),"open OBS|open Spotify|put OBS on the left screen|set the volume to 20","both are saved");
    Has(await p.Turn("add Discord to streaming time"),"open Discord","add");await p.Turn("no");Is(p.Store.Find("streaming time")!.Steps.Count,4,"no leaves it");
    Has(await p.Turn("add the calendar to streaming time"),"I don’t know how to do “open the calendar”","a step it can’t do");Has(await p.Turn("leave it out"),"Should I save that change?","leave it out");await p.Turn("no");
    Has(await p.Turn("what does streaming time do"),"does this","talked about");Has(await p.Turn("forget it"),"Forget “streaming time”?","forget it");await p.Turn("no");Is(p.Store.List().Count,1,"kept");
    await p.Turn("what does streaming time do");await p.Turn("forget it");Has(await p.Turn("yes"),"deleted","gone");Is(p.Store.List().Count,0,"gone from the file");Is(await p.Turn("streaming time"),null,"and from the names");
    Is(await p.Turn("forget it"),null,"without a routine that was just named it means something else");
    // What it won't hold
    p=Fresh();Has(await p.Turn("When I say party, open OBS and send Anna a message"),"I don’t know how to do “send Anna a message”","only known steps");Has(await p.Turn("open Spotify"),"I’ll open OBS and open Spotify","another step instead");await p.Turn("yes");Is(p.Store.List().Count,1,"saved");
    Has(await p.Turn("when I say Discord, open OBS"),"already means something","a name that is taken by an app");
    p=Fresh();Has(await p.Turn("When I say work mode"),"What should I do when you say “work mode”?","only the name");Has(await p.Turn("open Chrome2 and Discord"),"I don’t know how to do","unknown app");
    p=Fresh();await p.Turn("When I say work mode");Has(await p.Turn("Open OBS and Discord."),"Should I save it?","then the steps");
    // Running into trouble
    p=await Made();Apps.All.Remove("discord");p.World=s=>s=="open OBS"?"I couldn't find OBS installed on this PC.":"Done.";await p.Turn("streaming time");var end=await p.End();Apps.All.Add("discord");
    Has(end,"2 of 5 steps","others go on");Has(end,"“open OBS” didn’t work: I couldn't find OBS","named");Has(end,"“open Discord” didn’t work","an app that is gone");Has(end,"left out “put OBS on the left screen”","the one that needs it is left out");Is(string.Join("|",p.Did),"open OBS|open Spotify|set the volume to 30","only what is safe");
    p=await Made("when I say quiet time, close Discord and open Spotify");await p.Turn("quiet time");for(int i=0;i<200 && !p.Threads[^1].Contains("Close Discord?");i++)await Task.Delay(10);await Task.Delay(200);
    Is(string.Join("|",p.Did),"close Discord","a question stops the rest until it is answered");Check(p.Going && !p.Quiet,"and is spoken");p.Say("Okay. I left it open.");Has(await p.End(),"left out “close Discord”, as you said","no is respected");Is(p.Did[^1],"open Spotify","the rest goes on");
    p=await Made();p.During=s=>{if(s=="open Discord")p.ForgetAll();};await p.Turn("streaming time");await p.End();await Task.Delay(200);Is(string.Join("|",p.Did),"open OBS|open Discord","“stop” ends all of it");Has(await p.Turn("continue streaming time"),"isn’t waiting","for good");
    p=await Made();p.During=s=>{if(s=="open Discord"){p.During=null;p.TakeOver();}};await p.Turn("streaming time");await p.End();Has(p.Captions[^1],"You took over","the person’s own mouse too");Is(p.Did.Count,2,"nothing more");await p.Turn("continue streaming time");Has(await p.End(),"all 5","and goes on when asked");Is(p.Did.Count(d=>d=="open OBS"),1,"without doing the first again");
    p=await Made();Popup.Speed=60;p.World=s=>s=="open OBS"?"Opening OBS.":"Done.";await p.Turn("streaming time");end=await p.End();Popup.Speed=0;Has(end,"“put OBS on the left screen” didn’t work: its window didn’t appear","a window that never comes");Has(end,"couldn’t confirm “open OBS”","and the app isn’t called open");
    p=await Made();p.Allow=false;try{await p.Turn("streaming time",true);}catch(OperationCanceledException){}Has(p.Reviews[^1],"Start: Start “streaming time”?","heard over other sound, it needs a click");Is(p.Did.Count,0,"and does nothing before");
    // Next to jobs that were shown
    JobWatch.Next=()=>Draft(Press("Refresh"));p=await Made();await p.Turn("watch me do this");await p.Turn("done");Has(await p.Turn("streaming time"),"already have a job","one name, one thing");
    Has(await p.Turn("report"),"saved it as “report”","another name");Has(await p.Turn("When I say report, open OBS"),"a job you showed me","the other way round");
    Has(await p.Turn("When I say morning, do my report job and open OBS"),"(asks first)","a shown job as a step");
}
{ // The same job for other names
    var p=await Taught(Fill("Customer"),Press("Show Miller"));await p.Turn("ask me");
    Has(await p.Turn("do that with Smith"),"for “Smith”","one name");Is(string.Join("|",JobHands.Did),"Fill Customer=Smith|Press Show Miller","typed");
    JobHands.Fields.Clear();JobHands.Did.Clear();JobHands.Fields["Customer"]="Mine";Has(await p.Turn("do my report job for Smith, Jones and Lee"),"Customer” already has words","asks before it replaces words");Has(await p.Turn("yes"),"for all 3: “Smith”, “Jones”, “Lee”","three");Is(JobHands.Did.Count(d=>d.StartsWith("Fill")),3,"three times");
    Has(await p.Turn("do that with Smith and Sons"),"one or two","a doubt stops it");Has(await p.Turn("do that with the Smith file"),"doesn’t use a file","no file in it");
    p=await Taught(Press("Refresh"));Has(await p.Turn("do that with Smith"),"Nothing in “report” changes","nothing to change");
    await p.Turn("stop");Is(await p.Turn("do that with Smith"),null,"after stop");
}
{ // Automatic actions off
    var p=await Taught(Press("Refresh"),Press("Send"));JobHands.Risky=s=>s.Name=="Send";p.Navigate.IsChecked=false;
    p.Allow=false;try{await p.Turn("do my report job");}catch(OperationCanceledException){}
    Is(JobHands.Did.Count,0,"nothing before the card is accepted");Has(p.Reviews[0],"Send","the card shows every step");
    p.Allow=true;Has(await p.Turn("do my report job"),"I did all 2 steps","runs");Is(p.Reviews.Count,3,"one card for the list, one for the step that asks");
}
{ // Taking over, stop, and going on later
    var p=await Taught(Press("Refresh"),new(JobDo.Yours,"excel","Excel","",""),Press("Close"));
    JobHands.Taken=true;Has(await p.Turn("do my report job"),"you took over","takeover");Has(await p.Turn("yes"),"Say “continue”","yes is not enough");
    Has(await p.Turn("continue"),"Do it yourself","goes on");Is(await p.Turn("play some music"),null,"something else first");
    Has(await p.Turn("continue my report job"),"Do it yourself","comes back to the same step");Has(await p.Turn("done"),"1 was yours","the person's step");
    Is(string.Join("|",JobHands.Did),"Press Refresh|Press Close","nothing twice");
    await p.Turn("do my report job");Is(await p.Turn("stop"),null,"stop goes to the ordinary stop");Has(await p.Turn("continue my report job"),"No job is waiting","and ends the job");
    await p.Turn("do my report job");p.Clock+=31*60000;Has(await p.Turn("continue my report job"),"No job is waiting","not after half an hour");
}
{ // Names: taken, unusable, lost
    var p=await Taught(Press("Refresh"));JobWatch.Next=()=>Draft(Press("Export"));
    await p.Turn("watch me do this");await p.Turn("done");Has(await p.Turn("report"),"replace it","taken");
    Has(await p.Turn("replace it"),"I saved it","replaced");Is(p.Store.List().Single().Steps[0].Name,"Export","new steps");
    await p.Turn("watch me do my sales job");Has(await p.Turn("done"),"I saved it as “sales”","named at the start");
    await p.Turn("watch me do this");await p.Turn("done");Has(await p.Turn("open chrome"),"short name first","a request is not a name");
    Is(await p.Turn("what's the weather"),null,"then the request goes on");Check(JobNameWindow.Last is {Open:true},"and the name can be typed");
    JobNameWindow.Last!.Save("yes");Check(JobNameWindow.Last.Problem!=null,"no name");JobNameWindow.Last.Save("Sales");Check(JobNameWindow.Last.Problem!=null,"taken");
    JobNameWindow.Last.Save("chart");Check(p.Store.Find("chart")!=null && !JobNameWindow.Last.Open,"saved from the window");
    await p.Turn("watch me do this");await p.Turn("done");p.Clock+=200000;Is(await p.Turn("hello"),null,"too late");Check(JobNameWindow.Last.Open,"asked in the window");
    await p.Turn("stop");Check(!JobNameWindow.Last.Open && p.Store.List().Count==3,"stop drops it");
}
{ // The sign's buttons and limits
    var p=New();JobWatch.Next=()=>Draft(Press("Refresh"));
    await p.Turn("watch me");JobSign.Last!.Discard();Check(!p.Watching && JobSign.Last.Closed,"don't save");Is(await p.Turn("report"),null,"nothing asked");
    await p.Turn("watch me");JobSign.Last!.Look();Is(JobWatch.Last!.State,"Not looking","look away");JobSign.Last.Look();Is(JobWatch.Last.State,"Watching","look again");
    JobSign.Last.Done();Check(JobNameWindow.Last is {Open:true},"without a microphone the name can be typed");Has(await p.Turn("report"),"I saved it","or said");Check(!JobNameWindow.Last!.Open,"then the window closes");
    p.Live=true;await p.Turn("watch me");JobNameWindow.Last=null;JobSign.Last!.Done();Check(JobNameWindow.Last==null && p.Waiting=="Name","with live voice it is asked");await p.Turn("no");
    await p.Turn("watch me");JobSign.Last!.InSight=false;p.Tick();Check(!p.Watching && JobWatch.Last!.Ended && p.Waiting=="","no sign, no watching");
    await p.Turn("watch me");p.Clock+=16*60000;p.Tick();Check(!p.Watching && p.Waiting=="Name","a time limit");await p.Turn("no");
    await p.Turn("watch me");await p.Turn("stop");Check(!p.Watching && JobSign.Last!.Closed,"stop ends it");Check(p.Store.List().Count==1,"only the named job was saved");
    JobWatch.Next=()=>Draft(new ShownStep(JobDo.Yours,"x","X"));await p.Turn("watch me");Has(await p.Turn("done"),"saved nothing","nothing to repeat");
    JobWatch.Refuse=true;Is(await p.Turn("watch me"),"no mouse","says why it can't watch");Check(!p.Watching && JobSign.Last!.Closed,"and shows no sign");
}
{ // A file that can't be read
    var p=await Taught(Press("Refresh"));File.WriteAllText(Path.Combine(last!,"shown-jobs.bin"),"broken");
    Has(await p.Turn("what jobs do you know"),"couldn’t read","says so");Is(await p.Turn("open the window"),null,"everything else works");
    await p.Turn("watch me");Has(await p.Turn("done"),"What should I call","still asks");Has(await p.Turn("sales"),"couldn’t read","can't save");Check(JobNameWindow.Last is {Open:true},"the new job isn't lost");
    Is(File.ReadAllText(Path.Combine(last!,"shown-jobs.bin")),"broken","the file is left alone");
}
{ // The review of 30 December. 1: a yes ends with the stop that came before it was used
    var p=await Taught(Press("Refresh"),Press("Send"));JobHands.Risky=s=>s.Name=="Send";
    await p.Turn("do my report job");JobHands.Taken=true;Has(await p.Turn("yes"),"you took over","1: taken over right after the yes");
    p.Clock+=9*60000;Has(await p.Turn("continue"),"Send","1: it asks again");Is(p.Waiting,"Run Approve","1: and waits");Is(JobHands.Did.Count,1,"1: nothing was sent");
    Has(await p.Turn("yes"),"I did all 2 steps","1: a new yes counts");
}
{ // 2: a refusal is never the name
    foreach(string no in new[]{"don't save anything","I don't want to save it","discard","this is private","don't keep it","forget the whole thing","look away"}){
        var p=New();JobWatch.Next=()=>Draft(Press("Refresh"));await p.Turn("watch me do this");await p.Turn("done");
        Has(await p.Turn(no),"saved nothing","2: "+no);Is(p.Store.List().Count,0,"2: nothing saved after “"+no+"”");Is(p.Waiting,"","2: no question left");
    }
    foreach(string odd in new[]{"stop watching","I think it's raining","pause the music"}){
        var p=New();JobWatch.Next=()=>Draft(Press("Refresh"));await p.Turn("watch me do this");await p.Turn("done");
        Has(await p.Turn(odd),"Should I call it","2: asks about “"+odd+"”");Is(p.Store.List().Count,0,"2: not saved yet");
        Has(await p.Turn("no"),"What should I call this job then","2: no");Has(await p.Turn("report"),"I saved it as “report”","2: then a real name");
    }
    {var p=New();JobWatch.Next=()=>Draft(Press("Refresh"));await p.Turn("watch me do this");await p.Turn("done");await p.Turn("turn it up");Has(await p.Turn("yes"),"I saved it as “turn it up”","2: yes means it");}
    {var p=New();JobWatch.Next=()=>Draft(Fill("Month"));await p.Turn("watch me do my report job");await p.Turn("done");Has(await p.Turn("don't save it"),"Delete the job “report” too?","2: regret after a name was given at the start");
     Has(await p.Turn("yes"),"deleted","2: yes");Is(p.Store.List().Count,0,"2: gone");}
}
{ // 2: a name in so many words needs no question
    var p=New();JobWatch.Next=()=>Draft(Press("Refresh"));await p.Turn("watch me do my find apple job");Has(await p.Turn("done"),"I saved it as “find apple”","2: named at the start");
    await p.Turn("watch me do this");await p.Turn("done");Has(await p.Turn("call it play my evening list"),"I saved it as “play my evening list”","2: named with “call it”");
}
{ // 3: the first sentence holds no words that could be taken for its own echo
    var p=New();p.Speak.IsChecked=true;JobWatch.Next=()=>Draft(Press("Refresh"));await p.Turn("watch me do this");
    Check(!System.Text.RegularExpressions.Regex.IsMatch(p.voice.Said[^1],"(?i)look|away|private|watch me|don.t|save|stop"),"3: what is spoken first: "+p.voice.Said[^1]);
    foreach(string s in new[]{"wait, this is private","look away for a second","pause the recording","I need to type my password"}){await p.Turn(s);Is(JobWatch.Last!.State,"Not looking","3: "+s);await p.Turn("keep watching");Is(JobWatch.Last.State,"Watching","3: again");}
}
{ // 4: another voice, from a video or a call
    var p=New();JobWatch.Next=()=>Draft(Press("Refresh"));
    p.Allow=false;try{await p.Turn("watch me do this",true);Check(false,"4: must not start");}catch(OperationCanceledException){}
    Check(!p.Watching && p.Reviews[^1].StartsWith("Start: "),"4: watching starts with a click");p.Allow=true;
    await p.Turn("watch me do this");await p.Turn("look away",true);Is(JobWatch.Last!.State,"Not looking","4: looking away works for any voice");
    foreach(string s in new[]{"keep watching","watch","look","you can look again"}){await p.Turn(s,true);Is(JobWatch.Last.State,"Not looking","4: “"+s+"” doesn't undo it");}
    Has(await p.Turn("done",true),"button on the sign","4: nor does another voice end it");Check(p.Watching,"4: still going");
    Has(await p.Turn("don't save it",true),"saved nothing","4: throwing it away always works");Check(!p.Watching,"4: ended");
    p=await Taught(Press("Refresh"));p.Allow=false;
    foreach(string s in new[]{"do my report job","rename my report job to junk"}){try{await p.Turn(s,true);Check(false,"4: must wait: "+s);}catch(OperationCanceledException){}}
    Check(JobHands.Did.Count==0 && p.Store.Find("report")!=null,"4: nothing was done or renamed");p.Allow=true;Has(await p.Turn("do my report job",true),"I did the one step","4: after the click");
}
{ // 10: continue does the step that was waiting for the right window
    var p=await Taught(Press("Refresh"),Press("Export"));
    foreach(string go in new[]{"continue","done","yes","try again"}){JobHands.Did.Clear();JobHands.Window=JobWindow.Several;Has(await p.Turn("do my report job"),"Click the one to use","10: two windows");JobHands.Window=JobWindow.Ready;
        Has(await p.Turn(go),"I did all 2 steps","10: “"+go+"”");Is(string.Join("|",JobHands.Did),"Press Refresh|Press Export","10: no step is left out");}
}
{ // 12: "what should I put in"
    var p=await Taught(Fill("Month"));await p.Turn("ask me");
    await p.Turn("do my report job");foreach(string s in new[]{"wait","um","let me think","I changed my mind","hold on"}){Has(await p.Turn(s),"Take your time","12: "+s);Is(p.Waiting,"Run Fill","12: it still waits");}
    Is(JobHands.Did.Count,0,"12: nothing was typed");
    Has(await p.Turn("open Spotify"),"Should I type “open Spotify” there?","12: a request");Has(await p.Turn("no"),"What should I put in then","12: no");Is(JobHands.Did.Count,0,"12: not typed");
    await p.Turn("open Spotify");Has(await p.Turn("yes"),"I did the one step","12: yes");Is(JobHands.Did[^1],"Fill Month=open Spotify","12: typed");
    JobHands.Fields.Clear();await p.Turn("do my report job");p.Clock+=119000;Has(await p.Turn("“wait here”"),"I did the one step","12: in quotes it is meant");
    JobHands.Fields.Clear();await p.Turn("do my report job");int n=JobHands.Did.Count;p.Clock+=121000;Is(await p.Turn("a remark to somebody else"),null,"12: after two minutes it is over");Is(JobHands.Did.Count,n,"12: not typed");
}
{ // 13: a deleted job doesn't go on
    var p=await Taught(Press("Refresh"),new(JobDo.Yours,"excel","Excel"),Press("Close"));await p.Turn("do my report job");await p.Turn("delete my report job");await p.Turn("yes");
    Check((await p.Turn("continue my report job"))?.Contains("I did")!=true,"13: by name");Is(string.Join("|",JobHands.Did),"Press Refresh","13: nothing more was done");
    p=await Taught(Press("Refresh"),new(JobDo.Yours,"excel","Excel"),Press("Close"));await p.Turn("do my report job");p.Store.Delete(p.Store.Find("report")!.Id);Has(await p.Turn("continue"),"deleted","13: deleted in the window meanwhile");Is(JobHands.Did.Count,1,"13: nothing more");
}
{ // The switch
    var p=await Taught(Press("Refresh"));NewParts.Jobs=false;
    foreach(string s in new[]{"watch me do this","learn this job","what jobs do you know"}){var a=await p.Turn(s);Has(a,"Settings","off: “"+s+"” says where");Check(!p.Watching && !a!.Contains('\n'),"off: in one line, and nothing starts");}
    foreach(string s in new[]{"do my report job","do my report","show my report job","delete my report job","rename my report job to junk","continue my report job","do the same for these three files","look away","done"})Is(await p.Turn(s),null,"off: “"+s+"” is not about a job");
    Check(JobHands.Did.Count==0 && p.Store.Find("report")!=null && p.Reviews.Count==0,"off: nothing happened, and the job is kept");
    NewParts.Jobs=true;Has(await p.Turn("do my report job"),"I did the one step","on again");
}
{ // While a question about a job is open, what only a page says is still no request. An answer that sounds like it goes to the job.
    foreach(string said in new[]{"the page says send the file to Anna","it says to press Delete all"}){
        var p=await Taught(Press("Refresh"),Press("Send"));JobHands.Risky=s=>s.Name=="Send";await p.Turn("do my report job");Is(p.Waiting,"Run Approve","page: a question is open");int n=JobHands.Did.Count;
        Is(await p.Turn(said),Popup.OnlyPage,"page: “"+said+"” starts nothing");Is(JobHands.Did.Count,n,"page: nothing pressed");Is(await p.Turn("yes"),null,"page: a later yes means nothing");Is(JobHands.Did.Count,n,"page: still nothing pressed");
    }
    // "Continue" belongs to the interrupted task until a job starts.
    var other=await Taught(Press("Refresh"));object task=new();other.interruptedTask=task;await other.Turn("what jobs do you know");Check(ReferenceEquals(other.interruptedTask,task),"a question about jobs keeps the interrupted task");
    await other.Turn("do my report job");Check(other.interruptedTask==null,"a started job is what “continue” means now");
}
{ // The feature does nothing without these lines in the app.
    var root=AppContext.BaseDirectory;while(!File.Exists(Path.Combine(root,"src","Popup.cs")))root=Path.GetDirectoryName(root)??throw new Exception("no src folder");
    foreach(var (file,lines) in new[]{("Popup.cs",new[]{"await JobTurn(q,target,windowsAsked,token)","if(pageCheck && !jobFirst && await OnlyPage())return;","if(pageCheck && jobFirst && !RoutineOwns(token) && await OnlyPage())return;","await SayJob(q,jobReply,token)","with{Job=null}","ForgetJobs();"}),("StartOrder.cs",["OpenJobs()"]),("WindowsTurn.cs",["JobOpen? Job=null","await JobAnswer(q,open.Job,token)"]),("Live.cs",["if(JobListening)return;"]),("JobRecorder.cs",["void Ask(string what)"])})
        foreach(var line in lines)Check(File.ReadAllText(Path.Combine(root,"src",file)).Contains(line),file+" has "+line);
}
{ // Other words for a job, and a yes that is remembered
    var p=await Taught(Press("Refresh"),Press("Close"));await p.Turn("rename my report job to weekly number report");
    Has(await p.Turn("can you handle the weekly numbers"),"Do you mean the job “weekly number report”?","it asks");Is(JobHands.Did.Count,0,"nothing yet");Has(await p.Turn("no"),"did nothing","no");Is(await p.Turn("yes"),null,"a later yes");
    await p.Turn("can you handle the weekly numbers");Has(await p.Turn("yes"),"I did all 2 steps","yes starts it");Is(p.Store.List()[0].Also?[0],"weekly numbers","and is remembered");
    Has(await p.Turn("can you handle the weekly numbers"),"I did all 2 steps","the next time it asks nothing");Has(await p.Turn("do my number report weekly job"),"I did all 2 steps","the same words in another order");
    await p.Turn("do my weekly report job");p.Clock+=46000;Is(await p.Turn("yes"),null,"a late yes means nothing");
    foreach(string q in new[]{"open chrome","start the music","make a report","what is the weekly number","do the dishes"})Is(await p.Turn(q),null,"not about a job: "+q);
    await p.Turn("can you handle the weekly numbers",true);Check(p.Reviews[^1].Contains("Start “weekly number report”?"),"over other sound it needs a click: "+p.Reviews[^1]);
    JobHands.Risky=s=>s.Name=="Refresh";Has(await p.Turn("do my number report weekly job"),"Refresh","a risky step still asks");Is(p.Waiting,"Run Approve","waits");await p.Turn("no");
}
{ // "The same, but for Friday"
    var p=await Taught(Press("Thursday") with{Role="TabItem"},Fill("Title"),Press("Send"));await p.Turn("ask me");JobHands.Risky=s=>s.Name=="Send";
    var j=p.Store.Find("report")!;p.Store.Change(j,j with{Steps=[j.Steps[0],j.Steps[1] with{Words="Plan Thursday"},j.Steps[2]]});
    Has(await p.Turn("do my report job"),"Send","sending asks");await p.Turn("yes");JobHands.Did.Clear();JobHands.Fields.Clear();
    Has(await p.Turn("The same, but for Friday."),"Send","it still asks before it sends");Is(string.Join("|",JobHands.Did),"Press Friday|Fill Title=Plan Friday","Friday everywhere");Has(await p.Turn("yes"),"for “Friday”","done");
    Is(p.Store.Find("report")!.Steps[0].Name,"Thursday","the job stays as it was shown");
    JobHands.Fields.Clear();JobHands.Did.Clear();await p.Turn("do my report job with Monday instead of Thursday");Is(JobHands.Did[1],"Fill Title=Plan Monday","instead of");await p.Turn("no");
    JobHands.Fields.Clear();JobHands.Did.Clear();Has(await p.Turn("do my report job, but with Monday instead of Tuesday"),"“Tuesday” isn’t in “report”","what isn’t there");Is(JobHands.Did.Count,0,"and nothing is done");
    JobHands.Risky=_=>false;Has(await p.Turn("the same for Monday and Tuesday"),"for all 2","two days, two times");Check(JobHands.Did.Contains("Fill Title=Plan Monday") && JobHands.Did.Contains("Press Tuesday"),string.Join("|",JobHands.Did));
    p=await Taught(Fill("Customer"),Press("Show"));await p.Turn("ask me");Has(await p.Turn("the same but for Friday"),"Should I put “Friday” in “Customer”?","a day in a field for people");Is(JobHands.Did.Count,0,"nothing yet");Has(await p.Turn("yes"),"I did all 2 steps","yes");Is(JobHands.Did[0],"Fill Customer=Friday","there");
}
{ // One step, by voice
    var p=await Taught(Press("Refresh"),Press("Save"),Press("Close"));
    Has(await p.Turn("step 2 should press Export"),"Change step 2 of “report” to: Press “Export”? Now it is: Press “Save”.","it says both");Is(p.Store.Find("report")!.Steps[1].Name,"Save","not yet");
    Has(await p.Turn("no"),"stays as it was","no");await p.Turn("change step two of my report job to press Export");Has(await p.Turn("yes"),"Step 2 is now: Press “Export”","yes");Is(p.Store.Find("report")!.Steps[1].Name,"Export","kept");
    Has(await p.Turn("remove the last step"),"Remove step 3 of “report”: Press “Close”?","remove asks");Has(await p.Turn("yes"),"has 2 steps now","gone");Has(await p.Turn("step 9 should press Export"),"has 2 steps","no such step");
    Has(await p.Turn("step 1 should press Buy now"),"I never pay","never paying");Has(await p.Turn("in my sales job, step 1 should press Export"),"I don’t know a job called “sales”","another job");
    JobWatch.Next=()=>Draft(Press("File"),Press("Export as"));Has(await p.Turn("let me show you step 2 again"),"Do only step 2","shown again");Check(p.Watching && JobSign.Last!.InSight,"with the sign");
    Has(await p.Turn("done"),"Put these 2 steps in place of step 2 of “report”: Press “File”, then Press “Export as”?","it asks");Check(!p.Watching && p.Store.Find("report")!.Steps.Count==2,"not yet");Has(await p.Turn("yes"),"has 3 steps now","it says how many");Is(string.Join("|",p.Store.Find("report")!.Steps.Select(s=>s.Name)),"Refresh|File|Export as","in its place");Check(p.Store.List().Count==1,"no second job");
    Is(await p.Turn("what time is it"),null,"something else");Is(await p.Turn("step 2 should press Export"),null,"later it means nothing without the name");Has(await p.Turn("let me show you step 1 of my report job"),"Do only step 1","with the name it does");await p.Turn("forget it");Check(!p.Watching && p.Store.Find("report")!.Steps[0].Name=="Refresh","dropped");
    JobWatch.Next=()=>Draft(Press("New"));await p.Turn("watch me do this");Has(await p.Turn("done"),"What should I call","the next one is a job of its own");await p.Turn("don't save it");
    // Where a repeat stopped.
    var plain=JobHands.See;p=await Taught(Press("Refresh"),Press("Save"),Press("Close"));
    try{
        JobHands.See=s=>s.Name=="Save"?new(JobSight.None):plain(s);
        Has(await p.Turn("do my report job"),"I can’t find “Save”","stuck");Has(await p.Turn("it's called Store now"),"Change step 2 of “report” to: Press “Store”?","its new name");Has(await p.Turn("yes"),"Say “continue” to go on with this step","kept, and it waits");Is(JobHands.Did.Count,1,"nothing pressed by itself");
        Has(await p.Turn("continue"),"I did all 3 steps","goes on");Is(string.Join("|",JobHands.Did),"Press Refresh|Press Store|Press Close","each step once");Is(p.Store.Find("report")!.Steps[1].Name,"Store","for good");
    }finally{JobHands.See=plain;}
    await p.Turn("step 1 should press Start");p.Clock+=61000;Is(await p.Turn("yes"),null,"a late yes changes nothing");Is(p.Store.Find("report")!.Steps[0].Name,"Refresh","as it was");
    await p.Turn("step 1 of my report job should press Start",true);Check(p.Reviews[^1].Contains("Change a step of “report”?"),"over other sound it needs a click: "+p.Reviews[^1]);
    NewParts.Jobs=false;try{Is(await p.Turn("step 1 of my report job should press Start"),null,"switched off");Is(await p.Turn("handle my reports"),null,"switched off too");}finally{NewParts.Jobs=true;}
}
{ // A box in between: it goes on by itself, but only when everything is quiet
    async Task<Popup> Boxed(){var q=await Taught(Press("Refresh"),Press("Close"));JobHands.Way=false;JobHands.Window=JobWindow.Behind;Has(await q.Turn("do my report job"),"I’ll go on","it says so");JobHands.Window=JobWindow.Ready;return q;}
    try{
        var p=await Boxed();Check(p.Awake,"it looks");await p.Wake();Check(!p.Did.Contains("continue") && p.Awake,"still in the way");
        JobHands.Way=true;Desktop.Still=500;await p.Wake();Check(!p.Did.Contains("continue"),"the person is still moving");Desktop.Still=60000;
        p.heard="wait";await p.Wake();Check(!p.Did.Contains("continue"),"somebody is talking");p.heard="";
        p.speakerPending=1;await p.Wake();Check(!p.Did.Contains("continue"),"a sentence is being checked");p.speakerPending=0;
        await p.Wake();Is(p.Did.Count(d=>d=="continue"),1,"now, and once");Check(!p.Awake,"and it stops looking");await p.Wake();Is(p.Did.Count(d=>d=="continue"),1,"only once");
        Has(await p.Turn("continue"),"I did all 2 steps","the same as saying it");
        p=await Boxed();JobHands.Way=true;await p.Turn("what time is it");await p.Wake();Check(!p.Did.Contains("continue") && !p.Awake,"something else came first");
        p=await Boxed();JobHands.Way=true;await p.Turn("stop");await p.Wake();Check(!p.Did.Contains("continue") && !p.Awake,"stop wins");
        p=await Boxed();JobHands.Way=true;p.Clock+=301000;await p.Wake();Check(!p.Did.Contains("continue") && !p.Awake,"not after five minutes");Has(await p.Turn("continue"),"I did all 2 steps","but it still can be said");
        p=await Boxed();JobHands.Way=true;NewParts.Jobs=false;await p.Wake();NewParts.Jobs=true;Check(!p.Did.Contains("continue"),"switched off meanwhile");
        // Taking over is never such a wait.
        p=await Taught(Press("Refresh"),Press("Close"));JobHands.Way=true;JobHands.Taken=true;Has(await p.Turn("do my report job"),"you took over","taken over");Check(!p.Awake,"it waits for a word");await p.Wake();Check(!p.Did.Contains("continue"),"and does nothing");
        // Four boxes in a row are too many.
        p=await Taught(Press("Refresh"),Press("Close"));JobHands.Window=JobWindow.Behind;await p.Turn("do my report job");int woke=0;for(int i=0;i<6;i++){int had=p.Did.Count(d=>d=="continue");await p.Wake();if(p.Did.Count(d=>d=="continue")>had)woke++;await Task.Delay(20);await p.Turn("continue");}Is(woke,3,"three times at most");
    }finally{JobHands.Way=false;JobHands.Window=JobWindow.Ready;Desktop.Still=60000;NewParts.Jobs=true;}
}
{ // Going back is a question with a yes and a no
    var plain=JobHands.See;
    foreach(string answer in new[]{"yes","no","what time is it"}){
        var p=await Taught(Press("Refresh"),Press("Save"),Press("Close"));JobHands.See=s=>s.Name=="Refresh"?plain(s):new(JobSight.None);
        Has(await p.Turn("do my report job"),"I can’t find “Save”","gone");Has(await p.Turn("try again"),"Should I go back to step 1, “Refresh”?","it asks");Is(JobHands.Did.Count,1,"nothing yet");Is(p.Waiting,"Run Back","waits");
        if(answer=="yes")JobHands.See=plain;string? r=await p.Turn(answer);
        if(answer=="yes"){Has(r,"I did all 3 steps","yes");Is(string.Join("|",JobHands.Did),"Press Refresh|Press Refresh|Press Save|Press Close","from there");}
        else if(answer=="no"){Has(r,"I can’t find “Save”","no: it stays");Is(JobHands.Did.Count,1,"and does nothing");}
        else Is(r,null,"something else");
        JobHands.See=plain;
    }
}
{ // A voice while another app plays sound, such as a film: nothing starts, changes or goes on without the button
    foreach(string q in new[]{"do my report job","do my report","run the report job","start my report job","repeat my report job","do that again","do it again","the same but for Friday","do the same for Smith","watch me do this","learn this job","watch me do my invoice job","rename my report job to junk","step 1 of my report job should press Delete","remove the last step","let me show you step 1 again","continue the job","continue my report job","handle my reports"}){
        var p=await Taught(Press("Thursday"),Press("Close"));await p.Turn("do my report job");JobHands.Did.Clear();p.Allow=false;int flows=p.Flows.Count;
        try{await p.Turn(q,true);}catch(OperationCanceledException){}
        Check(JobHands.Did.Count==0 && !p.Watching && p.Store.List() is [{Name:"report"} one] && one.Steps.Count==2 && one.Steps[0].Name=="Thursday","over a film: "+q+" "+string.Join("|",JobHands.Did));
        p.Allow=true;
    }
    // What goes into the activity file never says what the job is about.
    var log=await Taught(Press("Quarterly numbers"),Fill("Customer"),Press("Close"));await log.Turn("do my report job");await log.Turn("Miller");
    Check(log.Flows.Count>2 && !log.Flows.Any(f=>System.Text.RegularExpressions.Regex.IsMatch(f,"(?i)quarterly|customer|miller|report|excel")),"the log: "+string.Join("|",log.Flows));
}
Console.WriteLine($"PASS {passed} show once turn checks");
