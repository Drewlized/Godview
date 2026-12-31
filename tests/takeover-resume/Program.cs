using DrewOrbit;

int passed=0;
void Check(bool ok,string what){if(!ok)throw new Exception("FAIL "+what);passed++;}

// What counts as asking to continue.
foreach(string yes in new[]{"continue","Continue.","resume","okay continue","please continue the task","keep going","carry on","go on","continue where you left off","pick up where you left off","can you resume that task please"})
    Check(TakeoverResume.Asked(yes),"asks: "+yes);
foreach(string no in new[]{"continue the video","resume playback","don't continue","do not resume","should I continue","continue to the next page","continue and send it","keep going then stop","go on YouTube","resume my last task","click continue","what does continue do","stop",""})
    Check(!TakeoverResume.Asked(no),"does not ask: "+no);
foreach(string said in new[]{"continue","resume","keep going","carry on"}){
    var heard=SpokenRepair.Resolve(said,"",false,false);
    Check(heard.Kind==SpokenRepair.Kind.Same,"speech repair leaves it alone: "+said);
}

// Which steps may happen twice.
foreach(string safe in new[]{"Scroll down in Notes","Switch to Notes","Click Edit “Search” in Notes","Click TabItem “View” in Settings","Press Tab in Notes","Press PageDown in Notes"})
    Check(TakeoverResume.Repeatable(safe),"repeatable: "+safe);
foreach(string once in new[]{"Click Button “Send” in Mail","Click Hyperlink “Delete” in Mail","Click CheckBox “Wi-Fi” in Settings","Type “hello” in Notes","Press Enter in Notes","Press Space in Notes","Press Backspace in Notes","Press Ctrl+A in Notes","Open Paint","Click 10%, 20% in Paint","Do something new"})
    Check(!TakeoverResume.Repeatable(once),"not repeatable: "+once);
Check(TakeoverResume.Key("Click Button “Next” in Setup 1")==TakeoverResume.Key("Click Button “Next” in Setup 2"),"a new window title does not hide a repeat");
Check(TakeoverResume.Key("Click Button “Next” in A")!=TakeoverResume.Key("Click Button “Back” in A"),"different buttons stay different");

const nint Mail=10,Other=20;
Popup App(){Desktop.Owners.Clear();Desktop.Owners[Mail]=1;Desktop.Owners[Other]=2;Desktop.Pointer=false;return new Popup();}

// Interrupted while looking. Nothing was sent, so continuing starts normally.
{
    var app=App();app.Begin("click Reports",Mail);
    Check(app.Offer().Contains("continue"),"offered while looking");
    Check(app.Ask("continue",Mail,out var go)==null && go?.Goal=="click Reports" && go.Window==Mail,"continues the same request");
    var again=app.Track("click Reports",Mail);
    Check(again==go && again.Count==0 && again.PlannerSteps().Count==0,"no earlier steps are invented");
    Check(app.Ask("continue",Mail,out go)==null && go==null,"one continue runs once");
}
// Something with its own time comes in between.
{
    var app=App();app.Begin("click Reports",Mail);app.Offer();
    Check(app.Ask("set the volume to 30",Mail,out var go,byItself:true)==null && go==null,"it does its own thing");
    Check(app.Ask("continue",Mail,out go)==null && go?.Goal=="click Reports","and the task still continues");
    app.Begin("click Reports",Mail);app.Offer();app.Ask("set the volume to 30",Mail,out go);
    Check(app.Ask("continue",Mail,out go)==null && go==null,"after a request of the person it doesn't");
}
// Interrupted between steps.
{
    var app=App();var task=app.Begin("open the report then send it",Mail);
    task.Sending("Click Button “Send” in Mail");task.Finished("Click Button “Send” in Mail");
    task.Sending("Click Edit “Note” in Mail");task.Finished("Click Edit “Note” in Mail");
    Check(!task.Repeats("Click Button “Send” in Mail"),"an uninterrupted task keeps its normal rules");
    Check(app.Offer().Contains("continue") && app.Ask("Continue.",Mail,out var go)==null && go==task,"continues after finished steps");
    app.Track(task.Goal,Mail);
    var steps=task.PlannerSteps();
    Check(steps.Count==3 && steps[^1]==TakeoverResume.Handover && !steps[^1].StartsWith("Click Edit "),"typing needs its field selected again");
    Check(task.Count==2,"finished steps still count toward eight");
    Check(task.Repeats("Click Button “Send” in Mail - 2 unread"),"a finished send is never sent again");
    Check(!task.Repeats("Click Edit “Note” in Mail"),"a field can be selected again");
    task.Sending("Click Button “Next” in Mail");task.Finished("Click Button “Next” in Mail");
    Check(!task.Repeats("Click Button “Next” in Mail"),"new steps after continuing keep their normal rules");
    Check(app.Offer().Contains("continue"),"a second takeover can continue too");
    app.Ask("continue",Mail,out go);app.Track(task.Goal,Mail);
    Check(go==task && task.Repeats("Click Button “Next” in Mail") && task.PlannerSteps().Count==4,"steps from both parts are protected");
}
// Interrupted while a step was being sent.
foreach(string step in new[]{"Click Button “Send” in Mail","Type “hello” in Mail","Press Enter in Mail","Open Paint"}){
    var app=App();app.Begin("send it",Mail).Sending(step);
    string text=app.Offer();
    Check(!text.Contains("continue") && text.Contains(TakeoverResume.Key(step)),"uncertain step is named, not continued: "+step);
    Check(app.Ask("continue",Mail,out var go)==null && go==null,"nothing to continue after: "+step);
}
{
    var app=App();var task=app.Begin("find the end",Mail);task.Sending("Scroll down in Mail");
    Check(app.Offer().Contains("continue") && app.Ask("continue",Mail,out var go)==null && go==task && task.Count==0,"an unfinished scroll can continue");
}
// Another window, a closed window, a reused handle and an old task.
{
    var app=App();app.Begin("click Reports",Mail);app.Offer();
    Check(app.Ask("continue",Other,out var go)?.Contains("Window 10")==true && go==null,"another window in front waits");
    Check(app.Ask("continue",Mail,out go)==null && go!=null,"continues once the window is back");
    app=App();app.Begin("click Reports",Mail);app.Offer();Desktop.Owners.Remove(Mail);
    Check(app.Ask("continue",Mail,out go)!.Contains("gone") && go==null,"a closed window ends it");
    app=App();app.Begin("click Reports",Mail);app.Offer();Desktop.Owners[Mail]=99;
    Check(app.Ask("continue",Mail,out go)!.Contains("gone") && go==null,"a reused window handle ends it");
    app=App();app.Begin("click Reports",Mail);app.Offer();app.Clock+=TakeoverResume.Lifetime+1;
    Check(app.Ask("continue",Mail,out go)!.Contains("five minutes") && go==null,"an old task expires");
    app=App();var moved=app.Begin("open Other then click Reports",Mail);moved.Finished("Open Other");moved.Follow(Other,2);app.Offer();
    Check(app.Ask("continue",Other,out go)==null && go?.Window==Other,"the task follows the window it opened");
}
// Any other request drops the task.
{
    var app=App();app.Begin("click Reports",Mail);app.Offer();
    Check(app.Ask("what time is it",Mail,out var go)==null && go==null && app.Ask("continue",Mail,out go)==null && go==null,"another request replaces it");
    app=App();app.Begin("click Reports",Mail);app.Offer();
    Check(app.Ask("continue",Mail,out go,allowed:false)==null && go==null,"a chat-only request never controls the PC");
    app=App();app.Begin("click Reports",Mail);
    app.Ask("hello",Mail,out _);
    Check(app.Offer()=="","a request without desktop steps offers nothing");
}
// Kept out: private words, drafts, pointing and a full step budget.
{
    foreach(string goal in new[]{"type my password","fill out the form"}){
        var app=App();app.Begin(goal,Mail);
        Check(app.Offer()=="","not kept: "+goal);
    }
    var pointed=App();pointed.Begin("click this",Mail);Desktop.Pointer=true;
    Check(pointed.Offer()=="","a pointed request needs a new point");
    var full=App();var task=full.Begin("long task",Mail);
    for(int i=0;i<TakeoverResume.StepLimit;i++)task.Finished("Click Button “"+i+"” in Mail");
    Check(full.Offer()=="","continuing never extends the eight step limit");
}
// "Continue" keeps what the job may save. Another tab, turned by the job or by the person, stays the person's own.
{
    LongTask Job(InterruptedTask t,bool turned){var job=new LongTask(null,true);job.Began(Mail,"notepad");if(turned)job.Turned(Mail);t.Job=job;t.Pressed=["View"];t.Looked("*Plan - Notepad");return job;}
    var app=App();var task=app.Begin("write a list and save it",Mail);var job=Job(task,true);job.Saved=true;
    Check(app.Offer().Contains("continue") && app.Ask("continue",Mail,out _)==null,"a job is offered again");
    var again=app.Track("write a list and save it",Mail);
    Check(again.Job==job && again.Job!.Saved && again.Pressed!.Single()=="View","the same job goes on, with what it saved and pressed");
    Check(!again.Job.MaySave(Mail),"another tab in front is still not saved");
    Check(!again.OtherDocument("Plan - Notepad") && !again.OtherDocument("*Plan - Notepad"),"the star for unsaved words is no other document");
    Check(again.OtherDocument("Diary - Notepad"),"the person turned to another document");
    Check(app.Track("write a list and save it",Mail).Job==null,"an ordinary request starts with an empty job");
    app=App();task=app.Begin("write a list and save it",Mail);Job(task,false);task.Sending("Save “Plan - Notepad”");
    Check(app.Offer()==" Check whether this finished before asking again: Save “Plan - Notepad”.","a save that may be on its way is not done twice");
}
// An ordinary repeat of the same words starts clean.
{
    var app=App();var task=app.Begin("click Next",Mail);task.Finished("Click Button “Next” in Mail");
    var fresh=app.Track("click Next",Mail);
    Check(fresh!=task && fresh.Count==0,"a new request never inherits old steps");
}
Console.WriteLine($"PASS {passed} takeover resume checks");

namespace DrewOrbit{
    // The small part of the app that TakeoverResumeTurn.cs uses.
    public partial class Popup{
        internal long Clock=1000;
        long Now=>Clock;
        static bool Sensitive(string text)=>text.Contains("password");
        internal InterruptedTask Begin(string goal,nint window){ContinueTurn(goal,window,true,out _);return TrackTask(goal,null,window);}
        internal InterruptedTask Track(string goal,nint window)=>TrackTask(goal,null,window);
        internal string Offer()=>OfferContinue();
        internal string? Ask(string words,nint front,out InterruptedTask? task,bool allowed=true,bool byItself=false)=>ContinueTurn(words,front,allowed,out task,byItself);
    }
    public static partial class Desktop{
        internal static readonly Dictionary<nint,uint> Owners=new();
        internal static bool Pointer;
        static void GetWindowThreadProcessId(nint window,out uint process)=>Owners.TryGetValue(window,out process);
        internal static bool AtPointer(string goal)=>Pointer;
        internal static string Name(nint window)=>"Window "+window;
    }
    internal static class DraftEvidence{internal static bool IsDraft(string goal)=>goal.StartsWith("fill");}
}
