using DrewOrbit;

int passed=0;
void Check(bool ok,string name){if(!ok)throw new Exception("FAIL "+name);passed++;}
void Has(string? got,string want,string name)=>Check(got?.Contains(want)==true,$"{name}: got “{got}”, not “{want}”");
void Is<T>(T got,T want,string name)=>Check(EqualityComparer<T>.Default.Equals(got,want),$"{name}: got “{got}”, not “{want}”");
JobStep Press(string n)=>new(JobDo.Press,"excel","Excel","Button",n);
JobStep Fill(string n)=>new(JobDo.Fill,"excel","Excel","Edit",n);
JobRecorder.Draft Draft(params JobStep[] s)=>new(s.ToList(),s.Select((x,i)=>(x,i)).Where(p=>p.x.Do==JobDo.Fill).ToDictionary(p=>p.i,_=>"March"),0);
string? last=null;
Popup New(){
    if(last!=null)Directory.Delete(last,true);
    Popup.Folder=last=Directory.CreateTempSubdirectory("show-once").FullName;JobHands.Did.Clear();JobHands.Fields.Clear();JobHands.Risky=_=>false;JobHands.Taken=false;JobWatch.Refuse=false;JobNameWindow.Last=null;
    return new();
}
async Task<Popup> Taught(params JobStep[] steps){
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
    JobWatch.Next=()=>Draft(new JobStep(JobDo.Yours,"x","X"));await p.Turn("watch me");Has(await p.Turn("done"),"saved nothing","nothing to repeat");
    JobWatch.Refuse=true;Is(await p.Turn("watch me"),"no mouse","says why it can't watch");Check(!p.Watching && JobSign.Last!.Closed,"and shows no sign");
}
{ // A file that can't be read
    var p=await Taught(Press("Refresh"));File.WriteAllText(Path.Combine(last!,"shown-jobs.bin"),"broken");
    Has(await p.Turn("what jobs do you know"),"couldn’t read","says so");Is(await p.Turn("open the window"),null,"everything else works");
    await p.Turn("watch me");Has(await p.Turn("done"),"What should I call","still asks");Has(await p.Turn("sales"),"couldn’t read","can't save");Check(JobNameWindow.Last is {Open:true},"the new job isn't lost");
    Is(File.ReadAllText(Path.Combine(last!,"shown-jobs.bin")),"broken","the file is left alone");
}
{ // The feature does nothing without these lines in the app.
    var root=AppContext.BaseDirectory;while(!File.Exists(Path.Combine(root,"src","Popup.cs")))root=Path.GetDirectoryName(root)??throw new Exception("no src folder");
    foreach(var (file,lines) in new[]{("Popup.cs",new[]{"await JobTurn(q,target,windowsAsked,token)","await SayJob(q,jobReply,token)","with{Job=null}","ForgetJobs();","OpenJobs()"}),("WindowsTurn.cs",["JobOpen? Job=null","await JobAnswer(q,open.Job,token)"]),("Live.cs",["if(JobListening)return;"]),("JobRecorder.cs",["void Ask(string what)"])})
        foreach(var line in lines)Check(File.ReadAllText(Path.Combine(root,"src",file)).Contains(line),file+" has "+line);
}
Console.WriteLine($"PASS {passed} show once turn checks");
