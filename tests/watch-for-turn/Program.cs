using DrewOrbit;
int passed=0;var failed=new List<string>();
void Check(bool ok,string what){if(ok)passed++;else failed.Add(what);}
void Has(string? got,string want,string what)=>Check(got?.Contains(want)==true,$"{what}: “{got}”");
SeenFile F(string n,long s)=>new(n,s,"7");

{
    var p=Popup.Make();var e=WatchEyes.Last;e.Files=[F("a.crdownload",5)];
    await p.Say("tell me when the download is done for 1 minute");
    e.ReadFails=true;await p.Pass(65);
    Check(p.Told.Count==1 && p.Told[0].Contains("couldn’t look") && p.Ran.Count==0,"failed reads give one honest expiry");
}
foreach(bool recovers in new[]{false,true}){
    var p=Popup.Make();var e=WatchEyes.Last;e.Files=[F("a.crdownload",5)];
    await p.Say("tell me when the download is done for 1 minute");
    e.Files=null;await p.Pass(8);
    Check(p.Told.Count==0 && p.Watching==1,"unreadable folder gets a quiet retry");
    if(recovers)e.Files=[F("a.zip",9)];
    await p.Pass(65);
    Check(p.Told.Count==1 && p.Told[0].Contains(recovers?"download is done":"couldn’t look") && p.Ran.Count==0,
        "unreadable download folder, recovered="+recovers);
}
{ // a download, and the folder
    var p=Popup.Make();var e=WatchEyes.Last;e.Files=[F("a.crdownload",5)];
    string? r=await p.Say("when the download is done, open the folder");
    Has(r,"I look only at your Downloads folder, for up to one hour","it says what and how long");Has(r,"stop watching","and how to end it");
    Check(p.waitBoard!.IsVisible && p.waitBoard.Rows is [{Title:"Watching: your downloads"}] && p.ClockRuns,"the sign is there");
    await p.Pass(6);Check(p.Told.Count==0 && p.Ran.Count==0,"nothing yet");
    e.Files=[F("a.zip",9)];await p.Pass(3);Check(p.Told.Count==0,"one look is not enough");
    Desktop.Still=300;await p.Pass(8);Check(p.Told is ["The download is done."] && p.Ran.Count==0,"it tells at once, and waits while the person works: "+string.Join("|",p.Told.Concat(p.Ran)));
    Check(p.waitBoard.Rows is [{Title:"Opening it when you pause"}],"the sign says so");
    Desktop.Still=1500;await p.Pass(2);Check(p.Ran.Count==0,"one and a half seconds is no pause");
    p.Free=false;Desktop.Still=5000;await p.Pass(2);Check(p.Ran.Count==0,"not during a task");
    p.Free=true;p.Playing=true;await p.Pass(2);Check(e.Did.Count==0,"not over a full-screen game");p.Playing=false;
    p.Free=true;await p.Pass(1);Check(e.Did is ["folder /made-up/Downloads"] && p.Reply=="Here’s the folder." && p.Watching==0 && !p.waitBoard.IsVisible && !p.ClockRuns,"then it opens the folder, once, and all is over: "+string.Join("|",e.Did)+p.Reply);
    await p.Pass(5);Check(e.Did.Count==1,"never twice");
}
{ // stopped
    var p=Popup.Make();var e=WatchEyes.Last;e.Files=[F("a.crdownload",5)];await p.Say("when the download is done, open the folder");
    e.Files=[];await p.Pass(12);Check(p.Told.Count==1 && p.Told[0].Contains("stopped before it was done") && p.Told[0].Contains("I opened nothing") && e.Did.Count==0 && p.Ran.Count==0,"a cancelled download opens nothing: "+string.Join("|",p.Told));
}
{ // a program is never opened
    var p=Popup.Make();var e=WatchEyes.Last;e.Files=[F("a.crdownload",5)];await p.Say("when the download is done open it");e.Files=[F("setup.exe",5)];await p.Pass(12);Has(p.Reply,"I only open documents","a program stays closed");
}
{ // a reply
    var p=Popup.Make();var e=WatchEyes.Last;Has(await p.Say("when Smith answers, show me"),"an answer from Smith and will tell you and show it","a chat");
    e.Sight=new(true,true,"Practice chat",[new(1),new(2),new(3,false)]);await p.Pass(4);Check(p.Told is ["Smith answered."] && e.Did is ["show"] && p.Reply=="Here it is.","it shows the chat: "+string.Join("|",p.Told)+string.Join("|",e.Did));
    p=Popup.Make();e=WatchEyes.Last;await p.Say("tell me when he answers");e.Sight=new(true,true,"Practice chat",[new(1),new(2),new(3)]);await p.Pass(4);Check(p.Told is ["Something new arrived in the chat."] && e.Did.Count==0 && p.Watching==0,"only told");
    p=Popup.Make();e=WatchEyes.Last;await p.Say("when he answers, show me");e.Sight=new(false,false);await p.Pass(8);Check(p.Told.Count==1 && p.Told[0].Contains("closed") && e.Did.Count==0,"a closed chat");
    p=Popup.Make();e=WatchEyes.Last;e.Problem="That is a private browser window.";Has(await p.Say("when he answers, show me"),"private browser window. I’m not watching","private");Check(p.Watching==0 && !p.waitBoard!.IsVisible && !p.ClockRuns,"nothing runs");
}
{ // a render
    var p=Popup.Make();var e=WatchEyes.Last;e.Sight=new(true,true,"Practice render",Bar:10,Bars:1);await p.Say("when the render finishes, open the folder");
    e.New="/made-up/Videos/out/film.mp4";e.Sight=e.Sight with{Bar=100};await p.Pass(9);Check(p.Told is ["The render is done."] && e.Did is ["folder /made-up/Videos/out"],"the folder with the new file: "+string.Join("|",e.Did));
    p=Popup.Make();e=WatchEyes.Last;e.Sight=new(true,true,"Practice render",Bar:10,Bars:1);await p.Say("when the render finishes, open the folder");e.Sight=e.Sight with{Bar=100};await p.Pass(9);Has(p.Reply,"I don’t know where it was saved","no new file");Check(e.Did.Count==0,"no guess");
    p=Popup.Make();e=WatchEyes.Last;e.Sight=new(true,true,"Practice render",Bar:10,Bars:1);await p.Say("when the render finishes, open Spotify");e.Sight=e.Sight with{Bar=null,Bars=0};await p.Pass(12);Check(p.Told.Count==1 && p.Told[0].Contains("Have a look") && p.Ran.Count==0,"a bar that is gone opens nothing");
    p=Popup.Make();e=WatchEyes.Last;e.Sight=new(true,true,"Practice render",Bar:100,Bars:1);Has(await p.Say("tell me when the render is done"),"already at its end","over already");Check(p.Watching==0,"no watch");
    p=Popup.Make();e=WatchEyes.Last;e.Sight=new(true,true,"Practice render",Bar:10,Bars:1);await p.Say("when the render finishes, open Spotify");e.Sight=e.Sight with{Bar=100};await p.Pass(9);Check(p.Ran is ["open Spotify"],"an app goes the normal way");
}
{ // no sign, no watch
    var p=Popup.Make();p.SignBroken=true;WatchEyes.Last.Files=[F("a.crdownload",5)];Has(await p.Say("tell me when the download is done"),"I’m not watching","no sign");Check(p.Watching==0,"no watch without it");
    p=Popup.Make();var e=WatchEyes.Last;e.Files=[F("a.crdownload",5)];await p.Say("tell me when the download is done");await p.Pass(3);p.SignBroken=true;int looks=e.Looks;await p.Pass(20);Check(e.Looks==looks,"it doesn’t look while the sign is hidden");p.SignBroken=false;await p.Pass(5);Check(e.Looks>looks,"and goes on after that");
}
foreach(bool wallClock in new[]{true,false}){
    var p=Popup.Make();WatchEyes.Last.Files=[F("a.crdownload",5)];
    await p.Say("when the download is done, open the folder for one minute");
    Check(p.Watching==1,"created deadline fixture");
    p.LateResult(wallClock);
    await p.Pass(5);
    Check(p.Watching==0 && p.Told.Count==1 && p.Told[0].Contains("couldn’t look") && p.Ran.Count==0,
        "late read never starts a follow-up, wall clock="+wallClock+" "+string.Join("|",p.Told));
}
{ // the end
    var p=Popup.Make();var e=WatchEyes.Last;e.Files=[F("a.crdownload",5)];await p.Say("tell me when the download is done for 2 minutes");await p.Pass(119);Check(p.Watching==1,"until then");await p.Pass(2);Check(p.Watching==0 && p.Told.Count==1 && p.Told[0].Contains("after 2 minutes") && p.Told[0].Contains("didn’t see it happen"),"two minutes: "+string.Join("|",p.Told));
    p=Popup.Make();WatchEyes.Last.Files=[F("a.crdownload",5)];Has(await p.Say("tell me when the download is done for 9 hours"),"for up to 4 hours, which is the most I do","four hours at most");
    p=Popup.Make();e=WatchEyes.Last;await p.Say("when he answers, show me");e.Sight=new(true,true,"Practice chat",[new(1),new(2),new(3)]);Desktop.Still=100;await p.Pass(310);Check(e.Did.Count==0 && p.Told[^1].StartsWith("You were busy") && p.Watching==0,"it doesn’t wait for ever: "+string.Join("|",p.Told));
    p=Popup.Make();e=WatchEyes.Last;e.Sight=new(true,true,"Practice render",Bar:10,Bars:1);await p.Say("tell me when the render is done for one minute");await p.Pass(30);Popup.At-=TimeSpan.FromHours(3);await p.Pass(29);Check(p.Watching==1,"a clock that is set back: until then");await p.Pass(2);Check(p.Watching==0 && p.Told is [var late] && late.Contains("after one minute"),"a clock that is set back makes it no longer: "+string.Join("|",p.Told));
    using var stuck=new ManualResetEventSlim();p=Popup.Make();e=WatchEyes.Last;e.Sight=new(true,true,"Practice render",Bar:10,Bars:1);await p.Say("tell me when the render is done for one minute");e.Stuck=stuck;p.Tick(3000);p.Tick(58000);Check(p.Watching==0 && p.Told is [var held] && held.Contains("after one minute") && !p.waitBoard!.IsVisible,"a look that hangs doesn’t hold up the end: "+string.Join("|",p.Told));stuck.Set();
}
{ // words that end it
    var p=Popup.Make();WatchEyes.Last.Files=[F("a.crdownload",5)];Check(await p.Say("stop watching")==null && await p.Say("what are you watching?")==null,"without a watch the words go on");
    await p.Say("tell me when the download is done");await p.Say("tell me when Smith answers");Check(p.waitBoard!.Rows.Count==2,"two rows");
    Has(await p.Say("what are you watching?"),"your downloads (for 1 hour more), an answer from Smith","the list");Check(await p.Say("stop watching my screen")==null && p.Watching==2,"the screen watch has its own words");
    Has(await p.Say("stop watching the download"),"your downloads","one of them");Check(p.Watching==1 && !p.ScreenStopped,"the other goes on");Has(await p.Say("stop watching"),"Smith","the rest");Check(p.Watching==0 && p.ScreenStopped && !p.waitBoard.IsVisible && !p.ClockRuns,"all is over");
    await p.Say("tell me when the download is done");p.Press(0);Check(p.Watching==0 && p.Captions.Count==1,"the cross");await p.Say("tell me when the download is done");p.Shut();Check(p.Watching==0,"closing the app");
    // Stopped in the middle of a look.
    await p.Say("when the download is done, open the folder");WatchEyes.Last.Files=[F("a.zip",5)];await p.Pass(3);await p.Say("stop watching");await p.Pass(9);Check(p.Ran.Count==0 && p.Told.Count==0,"nothing comes after “stop watching”");
}
{ // limits
    var p=Popup.Make();WatchEyes.Last.Files=[F("a.crdownload",5)];foreach(string n in new[]{"Anna","Bert","Cleo","Dora","Emil"})await p.Say($"tell me when {n} answers");Check(p.Watching==5,"five");Has(await p.Say("tell me when the download is done"),"five things","not six");Check(p.Watching==5,"still five");
    await p.Say("when Anna answers, show me");Check(p.Watching==5,"the same one again takes its place");
    await p.Say("stop watching Emil");Has(await p.Say("when the download is done, open Risky"),"not watching","what asks first is refused");Has(await p.Say("when the download is done, open Nowhere"),"not watching","what isn’t known is refused");Has(await p.Say("when the download is done, delete it"),"I can only tell you","one plain sentence");
    Check(await p.Say("don't tell me when the download is done")==null,"a no");
    p.dueAct=("tell me when the download is done",new(null,null));Check(await p.Say("tell me when the download is done")==null,"an action that is due is no request");
}
{ // automatic actions off
    var p=Popup.Make();var e=WatchEyes.Last;p.Navigate.IsChecked=false;Has(await p.Say("when he answers, show me"),"I’ll ask you before","it says so");e.Sight=new(true,true,"Practice chat",[new(1),new(2),new(3)]);await p.Pass(5);
    Check(e.Did.Count==0 && p.Open?.Each?.Question.Contains("Should I show it?")==true,"it asks, where the click rule sees it");Check(await p.Open!.Each!.Run(default)=="Here it is." && p.Ran is ["review"] && e.Did is ["show"],"after a yes");
    p=Popup.Make();p.Navigate.IsChecked=false;e=WatchEyes.Last;e.Files=[F("a.crdownload",5)];await p.Say("tell me when the download is done");e.Files=[F("a.zip",5)];await p.Pass(8);Check(p.Open==null && p.Told.Count==1,"telling needs no question");
}
{ // switched off
    var p=Popup.Make();NewParts.Watch=false;WatchEyes.Last.Files=[F("a.crdownload",5)];
    Has(await p.Say("tell me when the download is done"),"It is in Settings.","it says where the switch is");Check(p.Watching==0 && WatchEyes.Last.Looks==0,"and looks at nothing");
    foreach(string s in new[]{"stop watching","wait","what are you watching?","when he answers, delete it","tell me when Done appears","open Notepad"})Check(await p.Say(s)==null,"off, not mine: "+s);NewParts.Watch=true;
}
{ // another app plays sound
    var p=Popup.Make();WatchEyes.Last.Files=[F("a.crdownload",5)];p.Allow=false;Check(await p.Say("when the download is done, open the folder",true)==null && p.Watching==0 && p.Reviews.Count==1 && WatchEyes.Last.Looks==0,"no click, no watch, no look");
    p.Allow=true;await p.Say("tell me when the download is done for 1 minute",true);Check(p.Watching==1 && p.Reviews.Count==2,"after a click");
    p.Allow=false;await p.Say("tell me when the download is done for 4 hours",true);await p.Pass(62);Check(p.Watching==0,"another voice can’t make it longer");
    p.Allow=true;await p.Say("tell me when the download is done",true);await p.Say("stop watching",true);Check(p.Watching==0,"ending needs no click");
}
{ // every way to end it
    foreach(string s in new[]{"wait","stop watching","stop watching please","stop watching for it","you can stop watching now","quit watching","no more watching","don't watch any more","do not keep watching","forget the watch","hold on","not now","never mind","stop watching anything"}){
        var p=Popup.Make();WatchEyes.Last.Files=[F("a.crdownload",5)];await p.Say("tell me when the download is done");Has(await p.Say(s),"I stopped watching",s);Check(p.Watching==0,"ended by "+s);}
    foreach(string s in new[]{"stop","stop it","okay stop","cancel","never mind"}){var p=Popup.Make();await p.Say("tell me when the download is done");Has(p.StopWord(s),"I stopped watching","plain "+s);Check(p.Watching==0 && p.StopWord(s)==null,"over");}
    {var p=Popup.Make();await p.Say("tell me when the download is done");Check(p.StopWord("stop the music")==null && await p.Say("wait for me")==null && p.Watching==1,"other words don’t");
     Check(await p.Say("never mind",false,new(null,0,null,false,new("Close it?",_=>Task.FromResult(""))))==null && p.Watching==1,"“never mind” answers an open question first");}
    // While it waits for a pause.
    {var p=Popup.Make();var e=WatchEyes.Last;await p.Say("when he answers, show me");e.Sight=new(true,true,"Practice chat",[new(1),new(2),new(3)]);Desktop.Still=100;await p.Pass(6);await p.Say("wait");Desktop.Still=9000;await p.Pass(9);Check(e.Did.Count==0,"“wait” before it shows it");}
}
{ // The app calls it
    Check(File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"../../../../../src/DelayTurn.cs")).Contains("if(!other && StopWatchForWords(words) is string ended)"),"a plain “stop” reaches it");
    string src=Path.Combine(AppContext.BaseDirectory,"../../../../../src");string popup=File.ReadAllText(Path.Combine(src,"Popup.cs")),delay=File.ReadAllText(Path.Combine(src,"DelayTurn.cs")),live=File.ReadAllText(Path.Combine(src,"Live.cs"));
    Check(popup.IndexOf("await WatchForTurn(q,target,windowsAsked,token)") is >0 and int at && at<popup.IndexOf("&& WatchTurn(q)") && at<popup.IndexOf("await DelayTurn(q"),"Run asks it before the screen watch and the timers");
    Check(delay.Contains("waitBoard.Update(WaitingRows,") && delay.Contains("WaitingRows is {Count:0}") && delay.Contains("DropWatchFor(item)"),"the small list shows it, and its cross works");Check(live.Contains("StopWatches();StopWatchFor();"),"hiding and stopping end it");
    // Nothing that was seen is kept or logged.
    string turn=File.ReadAllText(Path.Combine(src,"WatchForTurn.cs")),eyes=File.ReadAllText(Path.Combine(src,"WatchForEyes.cs"));
    Check(!System.Text.RegularExpressions.Regex.IsMatch(turn+eyes,@"\b(?:Thread|Flow|TraceStep|File\.Write\w*|File\.Append\w*|Debug|brain|pastTasks)\b\s*[.(]"),"no log, no file, no model");
}
{ // "…, open the folder" was thought about as several requests first, which hides the list.
    NewParts.Watch=true;var p=Popup.Make();WatchEyes.Last.Files=[F("a.crdownload",5)];p.mode=2;
    string? said=await p.Say("when the download is done, open the folder");Check(said?.StartsWith("I’m watching")==true && p.Watching==1,"it watches after a sentence with a comma: "+said);
}
{ // a price
    var p=Popup.Make();var e=WatchEyes.Last;SeenNumber N(string s,decimal v)=>new(s,v,"$","1",0,0,0,9,9,"#");
    e.Sight=new(true,true,Number:N("$50",50));string? r=await p.Say("tell me when the price drops below 45 dollars");
    Has(r,"I’m watching for the price to go below 45 dollars and will tell you.","what it watches");Has(r,"It is $50 now.","the number it took");Check(p.waitBoard!.Rows is [{Title:"Watching: the price to go below 45 dollars"}],"the sign");
    e.Sight=e.Sight with{Number=N("$47",47)};await p.Pass(6);Check(p.Told.Count==0,"not yet");
    e.Sight=e.Sight with{Number=N("$44",44)};await p.Pass(6);Check(p.Told is ["The price went down from $47 to $44."] && e.Did.Count==0 && p.Ran.Count==0 && p.Watching==0,"told once, nothing done: "+string.Join("|",p.Told));
    p=Popup.Make();e=WatchEyes.Last;e.Sight=new(true,true,Number:N("$40",40));Has(await p.Say("tell me when the price drops below 45 dollars"),"already $40","already so");Check(p.Watching==0,"no watch");
    p=Popup.Make();e=WatchEyes.Last;e.Sight=new(true,true,Number:N("$40",40));await p.Say("tell me when the price changes for one minute");e.Sight=new(true,true);await p.Pass(65);Check(p.Told.Count==1 && p.Told[0].Contains("couldn’t look"),"out of sight at the end: "+string.Join("|",p.Told));
    p=Popup.Make();e=WatchEyes.Last;e.Sight=new(true,true,Number:N("$40",40));await p.Say("tell me when the price changes");Has(await p.Say("stop watching the price"),"stopped watching for the price to change","stopped");
    p=Popup.Make();e=WatchEyes.Last;e.Problem="I see 4 prices there.";Has(await p.Say("tell me when the price changes"),"I see 4 prices there. I’m not watching.","no guess");
    p=Popup.Make();Has(await p.Say("when the price drops, buy it"),"I can only tell you","never buys");
    NewParts.Watch=false;foreach(string q in new[]{"tell me when the price changes","tell me when it's finished","tell me when somebody writes"}){p=Popup.Make();Has(await p.Say(q),"once “Watch for something” is on","off: "+q);Check(p.Watching==0 && WatchEyes.Last.Looks==0,"off looks at nothing: "+q);}NewParts.Watch=true;
}
{ // "it"
    var p=Popup.Make();var e=WatchEyes.Last;e.Sight=new(true,true,"Practice",Busy:true);Has(await p.Say("tell me when it's finished"),"the work in that window and will tell you","it");
    e.Sight=e.Sight with{Busy=false};await p.Pass(12);Check(p.Told.Count==1 && p.Told[0].Contains("most likely finished") && p.Ran.Count==0,"it: "+string.Join("|",p.Told));
    p=Popup.Make();e=WatchEyes.Last;e.Problem="Nothing runs.";e.Files=[F("a.crdownload",5)];Has(await p.Say("tell me when it's finished"),"your downloads and will tell you","the download that runs");e.Files=[F("a.zip",9)];await p.Pass(6);Check(p.Told is ["The download is done."],"the download: "+string.Join("|",p.Told));
    p=Popup.Make();e=WatchEyes.Last;e.Problem="Nothing runs.";Has(await p.Say("tell me when it's finished"),"Nothing runs. I’m not watching.","nothing runs");
}
{ // somebody, anywhere
    var p=Popup.Make();var e=WatchEyes.Last;e.Problem="No chat.";e.Open=[new(9,"Practice Chat","Chat")];Has(await p.Say("tell me when somebody writes"),"only at the titles of your open windows","anywhere");
    await p.Pass(5);Check(p.Told.Count==0,"nobody yet");e.Open=[new(9,"Practice Chat","(1) Chat")];await p.Pass(4);Check(p.Told is ["Something new arrived in Practice Chat."] && e.Did.Count==0,"somebody: "+string.Join("|",p.Told));
    p=Popup.Make();e=WatchEyes.Last;e.Open=[new(5,"Front","Practice chat"),new(9,"Practice Chat","Chat")];Has(await p.Say("tell me when somebody writes"),"the chat in front and the titles","both");
    e.Sight=e.Sight with{Rows=[new(1),new(2),new(3)]};await p.Pass(4);Check(p.Told is ["Something new arrived in the chat."],"in the chat in front: "+string.Join("|",p.Told));
}
foreach(string f in failed)Console.WriteLine("FAIL "+f);
Console.WriteLine($"{(failed.Count==0?"PASS":"FAILED")} {passed} watch-for turn checks, {failed.Count} failed");
return failed.Count==0?0:1;
