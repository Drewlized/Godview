using DrewOrbit;

// The real RoutineTurn.cs, JobTurn.cs and SpeechCompletion.cs: making a routine by voice, running it, and everything
// a person can say or do in the middle. Nothing of Windows, no sound, no model.
int passed=0;var bad=new List<string>();string? last=null;
void Check(bool ok,string name){if(ok)passed++;else bad.Add(name);}
void Is<T>(T got,T want,string name)=>Check(EqualityComparer<T>.Default.Equals(got,want),$"{name}: “{got}” instead of “{want}”");
void Has(string? got,string want,string name)=>Check(got?.Contains(want)==true,$"{name}: no “{want}” in “{got}”");
Popup New(){
    if(last!=null)Directory.Delete(last,true);
    Popup.Folder=last=Directory.CreateTempSubdirectory("routine-turn").FullName;
    JobHands.Did.Clear();JobHands.Fields.Clear();JobHands.Risky=_=>false;JobHands.Taken=false;Desktop.Open.Clear();Desktop.Held=false;Popup.Speed=1;NewParts.Jobs=NewParts.Routines=true;
    return new();
}
async Task<Popup> Made(params string[] said){var p=New();foreach(string s in said){Has(await p.Ask(s),"Should I save it?","asks: "+s);Has(await p.Ask("yes"),"Saved","saved: "+s);}return p;}
string Did(Popup p)=>string.Join("|",p.Did);
Task<bool> Asks(Popup p,string what)=>Popup.Until(()=>p.Open==what && !p.CardOpen);
ShownStep Press(string n)=>new(JobDo.Press,"excel","Excel","Button",n);
const string night="When I say night time, close Discord, close Spotify and open OBS",stream="When I say streaming time, open OBS, open Discord and open Spotify";

{ // 0. A window by name, also when it is behind another one
    var p=await Made("When I say big time, open OBS, maximize OBS and close OBS");p.Say("big time");await Asks(p,"close OBS");
    Is(string.Join("|",p.Named),"maximize OBS","only the named window, and closing keeps its question");p.Say("no");await p.End();
}
{ // 1. What became of a question
    var p=await Made(night);p.Say("night time");Check(await Asks(p,"close Discord"),"the first question");
    p.Clock+=46000;await p.End();
    Is(Did(p),"close Discord","nothing after a question that nobody answered");Has(p.Threads[^1],"I got no answer about “close Discord”, so I stopped “night time”","and it is said");Check(p.voice.Said.Any(s=>s.Contains("no answer")),"aloud");Is(p.Open,"","no next question for a late yes");
    p.Say("yes");await p.End();Check(!Did(p).Contains("Spotify"),"a late yes closes nothing");
    p=await Made(night);p.Say("night time");await Asks(p,"close Discord");p.Say("yes");Check(await Asks(p,"close Spotify"),"yes goes on");p.Say("no");await p.End();
    Is(Did(p),"close Discord|yes: close Discord|close Spotify|no: close Spotify|open OBS","yes and no both go on");Has(p.Threads[^1],"2 of 3 steps are done. I left out “close Spotify”, as you said.","each as it was");
    p=await Made(night);p.Say("night time");await Asks(p,"close Discord");p.Say("okay");await Task.Delay(200);Is(p.Open,"close Discord","“okay” only repeats the question");Check(p.Going,"and it still waits");p.Say("yes");Check(await Asks(p,"close Spotify"),"then on");p.Say("stop");await p.End();
    // A card with a button
    async Task<Popup> Card(){var x=await Made(stream);x.World=s=>s=="open Discord"?"#Discord":Popup.Usual(s);x.Say("streaming time");Check(await Popup.Until(()=>x.CardOpen),"a card");await Task.Delay(150);return x;}
    p=await Card();p.Refuse();await p.End();Has(p.Threads[^1],"left out “open Discord”, as you said","“skip” on a card is a no, not done");Is(Did(p),"open OBS|open Discord|open Spotify","the others go on");
    p=await Card();p.Expire();await p.End();Is(Did(p),"open OBS|open Discord","a card whose time ran out ends it");Has(p.Threads[^1],"I got no answer about “open Discord”","and it is said");
    p=await Card();p.Accept();await p.End();Has(p.Threads[^1],"is done, all 3 steps","the button goes on");
}
{ // 2. Something else in the middle
    var p=await Made(night);p.Say("night time");await Asks(p,"close Discord");p.Say("what time is it");await p.End();
    Is(Did(p),"close Discord|what time is it","another request ends it and is answered");Check(p.Captions.Any(c=>c.Contains("I stopped “night time”")),"it is said");Check(!p.Threads[^1].Contains("steps"),"its answer is not the step’s");
    p=await Made(stream);var q=p;p.During=s=>{if(s=="open Discord"){q.During=null;q.Say("what time is it");}};p.Say("streaming time");await p.End();Is(Did(p),"open OBS|open Discord|what time is it","said during a step: the step ends, then the request");
    Is(await p.Ask("continue streaming time")=="",false,"goes on when asked");await p.End();Is(Did(p),"open OBS|open Discord|what time is it|open Spotify","only with what is left");
    foreach(string end in new[]{"stop night time","cancel the routine","stop the routine","cancel night time","stop","wait","hold on","that's wrong"})foreach(bool spoken in new[]{true,false}){
        p=await Made(night);p.Say("night time");await Asks(p,"close Discord");if(spoken)p.Say(end);else p.Type(end);await p.End();
        Is(Did(p),"close Discord","nothing more after “"+end+"” "+spoken);Is(p.Open,"","no question either");Check(!p.Going,"over");
        p.Say("yes");await p.End();Check(!Did(p).Contains("yes: "),"no yes after "+end);
    }
    foreach(string end in new[]{"stop streaming time","cancel the routine","wait","hold on","that's wrong"}){
        p=await Made(stream);var r=p;p.StepMs=40;p.During=s=>{if(s=="open Discord"){r.During=null;r.Say(end);}};p.Say("streaming time");await p.End();Is(Did(p),"open OBS|open Discord","in the middle of a step: "+end);
    }
    p=await Made(stream);p.Say("streaming time");await Popup.Until(()=>p.Did.Count==1);p.Say("stop streaming time");await p.End();Has(await p.Ask("continue streaming time"),"isn’t waiting","“stop” with its name leaves nothing");
}
{ // 3. By voice, the way SubmitSpeech hears it
    var p=New();Has(await p.Ask("When I say streaming time, open OBS and set the volume to 30"),"Should I save it?","asks");
    Has(await p.Ask("no, set the volume to 20"),"set the volume to 20. Should I save it?","a change is a change of the routine");Is(Did(p),"","and is not carried out");Is(p.Store.List().Count,0,"nor saved");
    Has(await p.Ask("actually, open Discord"),"open Discord","also with other words");Is(Did(p),"","not carried out either");Has(await p.Ask("yes"),"Saved","then yes");
    Is(string.Join("|",p.Store.List().SelectMany(j=>j.Steps).Select(s=>s.Name)),"open OBS|set the volume to 20|open Discord","as it was said");
    await p.Ask("change streaming time");Has(await p.Ask("no wait, remove Discord"),"Should I save that change?","the same for a change");Is(await p.Ask("no")=="Okay. I left it as it was.",true,"no");
    p=New();await p.Ask("open OBS");p.Did.Clear();p.Say("no, open Spotify");await p.End();Is(Did(p),"open Spotify","without a question a correction is still one");
}
{ // 4. Never itself, never another one
    var p=New();Has(await p.Ask("When I say the playlist, start the playlist and open OBS"),"can’t start itself","refused when it is made");Has(await p.Ask("leave it out"),"Should I save it?","without that step");await p.Ask("no");
    p=await Made("When I say movie night, open OBS");Has(await p.Ask("When I say bedtime, start movie night and open Discord"),"can’t start itself or another one","nor another one");await p.Ask("no");
    // Saved by an older version, or named so afterwards.
    p=New();p.Store.Add("playlist",RoutineText.Steps(["start the playlist","open OBS"]),DateTimeOffset.UtcNow);p.Say("the playlist");await Task.Delay(1500);
    Check(!p.Going,"it ends");Is(Did(p),"start the playlist|open OBS","each step once");p.Say("stop");await p.End();
    p=New();p.Store.Add("video",RoutineText.Steps(["resume the video","open OBS"]),DateTimeOffset.UtcNow);p.Say("the video");await Task.Delay(1500);Is(Did(p),"resume the video|open OBS","“resume” too");p.Say("stop");await p.End();
}
{ // 5. Continue
    var p=await Made(stream);var r=p;p.StepMs=60;p.During=s=>{if(s=="open OBS"){r.During=null;r.Say("continue streaming time");}};p.Say("streaming time");await p.End();
    Is(Did(p),"open OBS|open Discord|open Spotify","“continue” while it runs repeats nothing");Check(p.Threads.Any(t=>t.Contains("“streaming time” is already running")),"and says so");Has(p.Threads[^1],"is done, all 3 steps","and the step keeps its own answer");
    p=await Made(night);p.Say("night time");await Asks(p,"close Discord");p.Say("continue night time");await Task.Delay(200);Is(p.Open,"close Discord","the question stays");Has(p.Threads[^1],"It waits for your answer","and is named");p.Say("night time");await Task.Delay(200);Is(p.Open,"close Discord","also when its name is said again");
    p.Say("continue");await Task.Delay(200);Is(p.Open,"close Discord","or only “continue”");p.Say("yes");Check(await Asks(p,"close Spotify"),"then the answer");p.Say("yes");await p.End();Is(p.Did.Count(d=>d=="open OBS"),1,"each step once");
    async Task<Popup> Half(){var x=await Made(stream);x.During=s=>{if(s=="open OBS"){x.During=null;x.Say("what time is it");}};x.Say("streaming time");await x.End();x.Did.Clear();return x;}
    p=await Half();await p.Ask("continue streaming time");await p.End();Is(Did(p),"open Discord|open Spotify","goes on");
    p=await Half();await p.Ask("remove Discord from streaming time");await p.Ask("yes");Has(await p.Ask("continue streaming time"),"isn’t waiting","after a change there is nothing to go on with");Is(Did(p),"","no old step");
    p=await Half();await p.Ask("rename my streaming time job to live time");Has(await p.Ask("continue live time"),"isn’t waiting","nor after a new name");
    p=await Half();await p.Ask("delete streaming time");await p.Ask("yes");await p.Ask(stream);await p.Ask("yes");Has(await p.Ask("continue streaming time"),"isn’t waiting","nor for a new one with the same name");Is(Did(p),"","no old step");
    p=await Half();p.Store.Change(p.Store.List()[0],p.Store.List()[0] with{Steps=RoutineText.Steps(["open OBS"])});Has(await p.Ask("continue streaming time"),"isn’t waiting","nor when “My jobs” changed it");
}
{ // 6. The person's own hands
    var p=await Made(stream);p.Say("streaming time");await p.End();Has(p.Threads[^1],"all 3 steps","without the mouse it ends as always");
    // It waits for a window, and the mouse moves.
    p=await Made("When I say streaming time, open OBS, put OBS on the left screen and open Discord");p.World=s=>s=="open OBS"?"Paused OBS.":Popup.Usual(s);p.Say("streaming time");
    await Popup.Until(()=>p.Captions.Any(c=>c.StartsWith("2 of 3")));await Task.Delay(200);Desktop.Moves++;await Task.Delay(500);Desktop.Open.Add("obs");await p.End();Is(Did(p),"open OBS","the mouse between two steps ends it");Has(p.Captions[^1],"You took over","and it is said");
    await p.Ask("continue streaming time");await p.End();Is(Did(p),"open OBS|put OBS on the left screen|open Discord","the rest when asked");
    p=await Made("When I say streaming time, open OBS, put OBS on the left screen and open Discord");p.World=s=>s=="open OBS"?"Paused OBS.":Popup.Usual(s);p.Say("streaming time");await Popup.Until(()=>p.Captions.Any(c=>c.StartsWith("2 of 3")));await Task.Delay(200);Desktop.Held=true;await p.End();Desktop.Held=false;Is(Did(p),"open OBS","a key that is held too");
    // Moving in a step is Godview's own, and an answer needs the mouse.
    p=await Made(stream);p.During=_=>Desktop.Moves++;p.Say("streaming time");await p.End();Has(p.Threads[^1],"all 3 steps","what Godview moves itself is no takeover");
    p=await Made(night);p.Say("night time");await Asks(p,"close Discord");Desktop.Moves+=5;p.Say("yes");Check(await Asks(p,"close Spotify"),"the mouse while a question waits is no takeover");p.Say("stop");await p.End();
    p=await Made(stream);p.World=s=>s=="open Discord"?"!You used the mouse, so I stopped.":Popup.Usual(s);p.Say("streaming time");await p.End();Is(Did(p),"open OBS|open Discord","a takeover inside a step");Has(p.Captions[^1],"You took over","said");
    // Inside a job that was shown
    async Task<Popup> Job(){var x=New();JobWatch.Next=()=>new([Press("Refresh"),Press("Export")],new(),0);await x.Ask("watch me do this");await x.Ask("done");await x.Ask("report");Has(await x.Ask("When I say morning, do my report job and open OBS"),"(asks first)","a job as a step");await x.Ask("yes");x.Did.Clear();return x;}
    p=await Job();p.Say("morning");await p.End();Is(string.Join("|",JobHands.Did),"Press Refresh|Press Export","the job runs");Is(Did(p),"open OBS","and what follows");Has(p.Threads[^1],"all 2 steps","both");
    p=await Job();JobHands.Taken=true;p.Say("morning");await p.End();Is(Did(p),"","a takeover inside it ends the routine");Has(p.Captions[^1],"You took over, so I stopped “morning”","and it is said");Is(p.Open,"Run Takeover","the job itself can still go on");
    p=await Job();JobHands.Risky=s=>s.Name=="Export";p.Say("morning");await Popup.Until(()=>p.Open=="Run Approve");p.Clock+=46000;await p.End();Is(Did(p),"","its question ran out");Has(p.Threads[^1],"no answer","said");
    p=await Job();JobHands.Risky=s=>s.Name=="Export";p.Say("morning");await Popup.Until(()=>p.Open=="Run Approve");p.Say("yes");await p.End();Is(Did(p),"open OBS","its answer goes on");
    p=await Job();JobHands.Risky=s=>s.Name=="Export";p.Say("morning");await Popup.Until(()=>p.Open=="Run Approve");p.Say("what time is it");await p.End();Is(Did(p),"what time is it","another request ends both");
    NewParts.Jobs=false;p.Did.Clear();p.Say("morning");await p.End();Has(p.Threads[^1],"“do my report job” didn’t work","a shown job needs its own switch");Is(Did(p),"open OBS","the rest works without it");
}
{ // 7 and 8. Names
    foreach(string name in "one|both|go on|fine|forget it|enough|hold on|close everything|shut down|what time is it".Split('|')){var p=New();string said=await p.Ask("When I say "+name+", open OBS");Check(!said.Contains("Should I save it"),"not a name: "+name+": "+said);Is(p.Open,"","no question for "+name);}
    var x=await Made("When I say streaming time, open OBS");
    foreach(string name in "pause|open chrome|what time is it|enough|both|undo that|open OBS".Split('|')){Has(await x.Ask("rename my streaming time job to "+name),"already means something","no new name: "+name);Is(x.Store.List()[0].Name,"streaming time","kept");}
    Has(await x.Ask("rename my streaming time job to live time"),"is now called “live time”","a free one");x.Did.Clear();await x.Ask("live time");await x.End();Is(Did(x),"open OBS","and it works");
    x=New();x.Store.Add("music time",RoutineText.Steps(["start the video","open OBS"]),DateTimeOffset.UtcNow);Has(await x.Ask("rename my music time job to video"),"would start itself","nor one that a step would start");
    x=New();x.Store.Add("open chrome",RoutineText.Steps(["open OBS"]),DateTimeOffset.UtcNow);x.Say("open chrome");await x.End();Is(Did(x),"open chrome","a name from “My jobs” that means something keeps that meaning");
}
{ // 9. Answers that nobody knows
    var p=await Made("When I say streaming time, open OBS, set the volume to 30 and open Discord");p.World=s=>s.StartsWith("set")?"The change wasn’t accepted, and a screen still reads 40%.":s=="open Discord"?"Opening something. I haven’t changed anything.":Popup.Usual(s);p.Say("streaming time");await p.End();
    Has(p.Threads[^1],"1 of 3 steps are done","only what is known to have worked");Has(p.Threads[^1],"“set the volume to 30” didn’t work","named");
    p=await Made("When I say sound check, set the volume to 30");p.World=_=>"A new answer that nobody knows.";p.Say("sound check");await p.End();Has(p.Threads[^1],"0 of 1 steps are done. I couldn’t confirm “set the volume to 30”","an unknown answer is not success");
}
{ // 10. Over other sound
    foreach(string start in new[]{"streaming time","start streaming time","do streaming time again","repeat streaming time","do my streaming time job","streaming time again","redo my streaming time routine"}){
        var p=await Made("When I say streaming time, open OBS");p.Say(start,true);Check(await Popup.Until(()=>p.CardOpen),"a click first: "+start);Is(p.Reviews.LastOrDefault(),"Start: Start “streaming time”?","the card");Is(Did(p),"","nothing before");
        p.Accept();await p.End();Is(Did(p),"open OBS","then it runs");
        Is(p.Reviews.Count,1,"one click");p.Did.Clear();p.Say(start);await p.End();Is(Did(p),"open OBS","without other sound at once: "+start);
    }
}
{ // 11. Not saving
    foreach(string no in "don't save it|no, don't save it|do not save that|forget it|scrap that|discard it|I changed my mind|not yet|yes but not now|that's wrong|wait|hold on|never mind|cancel the routine|scratch that|actually, never mind".Split('|'))foreach(bool spoken in new[]{true,false}){
        var p=New();await p.Ask(stream);p.Say("");string said=await p.Ask(no,spoken);Is(p.Open,"","the question is gone: "+no+" → "+said);p.Say("yes");await p.End();Is(p.Store.List().Count,0,"nothing is saved after “"+no+"” and a later yes "+spoken);
    }
}
{ // The switch
    var p=await Made(stream);NewParts.Routines=false;
    Has(await p.Ask("When I say work mode, open OBS"),"in Settings.","one sentence where to turn it on");Check(!p.Threads[^1].Contains('\n'),"only that");Is(p.Open,"","no question");
    p.Did.Clear();foreach(string s in new[]{"streaming time","what routines do I have","forget streaming time","continue streaming time"}){p.Say(s);await p.End();Is(p.Did.LastOrDefault(),s,"means nothing: "+s);}
    NewParts.Routines=true;p.Did.Clear();p.StepMs=100;p.Say("streaming time");await Popup.Until(()=>p.Did.Count==1);NewParts.Routines=false;await p.End();Is(Did(p),"open OBS","turning it off ends it");
    p=New();NewParts.Jobs=false;await p.Ask(stream);await p.Ask("yes");p.Say("streaming time");await p.End();Is(Did(p),"open OBS|open Discord|open Spotify","works while shown jobs are off");
    Check(p.Flows.All(f=>!f.Contains("OBS") && !f.Contains("streaming")),"nothing of it in the log");
}
if(last!=null)Directory.Delete(last,true);
if(bad.Count>0){foreach(string b in bad)Console.WriteLine("FAIL "+b);throw new Exception(bad.Count+" failed");}
Console.WriteLine($"PASS {passed} routine turn checks");
