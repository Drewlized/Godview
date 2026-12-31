using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using DrewOrbit;

int failed=0,passed=0;
void Check(bool ok,string what){if(ok)passed++;else{failed++;}Console.WriteLine((ok?"PASS ":"FAIL ")+what);}

// What the line says.
void Says(string stage,string note,string request,string wanted,bool name=true){
    string got=SlowLine.Words(stage,note,request,name);
    Check(got==wanted,$"{(stage==""?"-":stage)} / {(note==""?"-":note)} / {request}: \"{got}\"");
}
Says("Thinking","Thinking…","why is the sky blue","Thinking about it.");
Says("Thinking","","open Photoshop","Working on it.");              // Not begun, so nothing is claimed.
Says("Thinking","Reading the window…","what is this","Looking at your screen.");
Says("Thinking","Sharing the marked window with some-model…","what is this","Looking at your screen.");
Says("Thinking","Loading local AI…","tell me a joke","Starting the AI model.");
Says("Thinking","Checking GitHub…","what is ffmpeg","Checking GitHub.");
Says("Thinking","Creating an image on this PC…","draw a cat","Making the picture.");
Says("Acting","","open Spotify","Opening Spotify.");
Says("Acting","","please open the calculator","Opening the calculator.");
Says("Acting","","open my bank","Opening your bank.");
Says("Acting","","open my bank","Opening it.",false);
Says("Acting","","go to youtube on monitor 2","Opening youtube.");
Says("Acting","","open it","Opening it.");
Says("Acting","","close Notepad","Closing Notepad.");
Says("Acting","","search for red shoes and open the first one","Searching for red shoes.");
Says("Acting","","click the save button","Looking for the save button.");
Says("Acting","","type dear Anna, I am sorry about Friday","Writing it.");   // Never the person's own text.
Says("Acting","","make it nicer","Working on it.");
Says("Acting","","open https://example.com/a?b=c","Opening it.");
Says("Acting","","find a really long description of some thing","Searching.");
Says("Observing","Reading controls on Display 2 · Right…","click save","Looking at the window.");
Says("Observing","Checking the result…\nclicked","click save","Checking the result.");
Says("Scrolling","","scroll down","Scrolling.");
Says("Looking for the file","","open my tax letter","Looking for the file.");
Says("YouTube","Opening My Very Private Video Title…","play that video","Working in YouTube.");
Says("YouTube","Finding the YouTube tab…","play that video","Finding the YouTube tab.");
Says("YouTube","Checking the player…","play that video","Checking the player.");
Says("Working","","delete that","Working on it.");
Says("Some new step","","whatever","Working on it.");
// None of them may hold a word that stops a job, and none asks or promises anything.
foreach(string stage in new[]{"Thinking","Acting","Observing","Scrolling","Checking","Capturing","Navigating","Drawing","YouTube","Working",""})
    foreach(string q in new[]{"open stop","close it","cancel my alarm","click cancel","open no man's sky","what now"}){
        string line=SlowLine.Words(stage,"",q,true);
        Check(!System.Text.RegularExpressions.Regex.IsMatch(line,@"(?i)\b(stop|cancel|no)\b") && line.EndsWith('.') && !line.Contains('?') && line.Length<=48,$"{stage}: \"{line}\" is one short sentence");
    }

// Its own line in the microphone, or the person.
const string screen="Looking at your screen.";
foreach(string s in new[]{"looking at your screen","at your screen","looking","Looking at your screen."})Check(SlowLine.IsLine(screen,s),$"\"{s}\" is the line");
foreach(string s in new[]{"stop","looking at your screen stop","wait","no","what is the weather","open Chrome","quiet","your screen no","cancel that","looking at your screen and open Chrome",""})Check(!SlowLine.IsLine(screen,s),$"\"{s}\" is the person");
foreach(var (line,said) in new[]{("Moving the window.","close the window"),("Looking at the window.","close the window"),("Finding the tab.","close the tab"),("Working on the page.","refresh the page"),
    ("Looking at your screen.","lock your screen"),("Looking for the file.","delete the file"),("Moving the window.","window the moving"),("Looking for the file.","the file looking"),("Looking at your screen.","read your screen")})
    Check(!SlowLine.IsLine(line,said),$"\"{said}\" during \"{line}\" is a request");
Check(SlowLine.IsLine("Looking at the links on the page.","looking at the lynx on the page"),"One misheard word in a long line still counts as the line");
Check(!SlowLine.IsLine("Looking at the links on the page.","close the links on this page"),"Two other words don't");
Check(!SlowLine.IsLine("Opening stop.","stop"),"Stop is never taken for the line");
Check(SlowLine.Rest("Opening Chrome.","Opening Chrome. Verified on display 1.")=="Verified on display 1.","The answer goes on after the line");
Check(SlowLine.Rest("Opening Chrome.","Opening Chrome.")=="","The same answer isn't said twice");
Check(SlowLine.Rest(screen,"This is Paint.")=="This is Paint.","Another answer is said whole");

async Task<string> After(int ms,string answer,System.Threading.CancellationToken t){await Task.Delay(ms,t);return answer;}
string[] Lines(Popup p,string answer)=>p.Captions.Select(c=>c.Text).Where(t=>t!=answer).ToArray();

var cases=new List<(string,Func<Task>)>();
void Case(string name,Func<Task> run)=>cases.Add((name,run));

Case("quick",async()=>{
    foreach(int ms in new[]{0,300,900,1300}){
        var p=new Popup();await p.Job("why",t=>After(ms,"Because.",t));await Task.Delay(300);
        Check(Lines(p,"Because.").Length==0 && p.voice.Log.All(l=>l.Text=="Because."),$"A job of {ms} ms gets no line");
    }
});
Case("slow",async()=>{
    var p=new Popup();long from=Environment.TickCount64;
    await p.Job("why",t=>After(4500,"Because.",t));
    var lines=Lines(p,"Because.");
    Check(lines.SequenceEqual(["Thinking about it."]),"A slow job gets exactly one line");
    long at=p.Captions[0].At-from;
    Check(at is >=1490 and <=1950,$"It comes after about a second and a half ({at} ms)");
    Check(p.voice.Did("ended","Thinking about it.") && p.voice.Did("ended","Because."),"The line and the answer are both spoken to the end");
    Check(p.Answer.Text=="Because.","The card holds the answer, not the line");
});
Case("quiet",async()=>{
    var p=new Popup();p.Speak.IsChecked=false;await p.Job("why",t=>After(2500,"Because.",t));
    Check(Lines(p,"Because.").Length==1 && p.voice.Log.Count==0,"With spoken answers off the line is only shown");
    p=new Popup();p.voice.Language="de";await p.Job("why",t=>After(2500,"Because.",t));
    Check(Lines(p,"Because.").Length==1 && !p.voice.Did("asked","Thinking about it."),"With another spoken language it is only shown");
});
Case("just before",async()=>{
    // The answer comes while the voice is still being made.
    var p=new Popup();p.voice.Prepare=700;long done=0;
    await p.Job("why",async t=>{await Task.Delay(1900,t);done=Environment.TickCount64;return "Because.";});
    Check(!p.voice.Did("sounds","Thinking about it."),"A line that nobody heard yet is dropped when the answer comes");
    long wait=p.voice.When("sounds","Because.")-done;
    Check(wait<900,$"The answer is not held up ({wait} ms, of which 700 to make its voice)");
});
Case("during",async()=>{
    var p=new Popup();long done=0;
    await p.Job("why",async t=>{await Task.Delay(1900,t);done=Environment.TickCount64;return "Because.";});
    Check(p.voice.Did("cut","Thinking about it."),"A line that is under way ends when the answer comes");
    long wait=p.voice.When("sounds","Because.")-done;
    Check(wait<=SlowLine.Finish+200,$"The answer starts within half a second ({wait} ms)");
});
Case("same start",async()=>{
    var p=new Popup();
    await p.Job("open Chrome",async t=>{p.State(2,"Acting");await Task.Delay(1900,t);return "Opening Chrome. Verified on display 1.";},note:"");
    Check(p.voice.Did("ended","Opening Chrome.") && p.voice.Did("ended","Verified on display 1."),"An answer that begins with the line goes on after it");
    p=new Popup();
    await p.Job("open Chrome",async t=>{p.State(2,"Acting");await Task.Delay(4000,t);return "Opening Chrome.";},note:"");
    Check(p.voice.Log.Count(l=>l.What=="sounds")==1,"The same sentence is said once");
});
Case("streamed",async()=>{
    var p=new Popup();
    await p.Job("why",async t=>{await Task.Delay(1000,t);p.Answer.Text="Because the";await Task.Delay(2000,t);return "Because the sun.";});
    Check(Lines(p,"Because the sun.").Length==0,"No line once the answer is being written");
});
Case("question",async()=>{
    var p=new Popup();
    await p.Job("delete it",async t=>{await Task.Delay(900,t);p.State(4,"Review");p.Answer.Text="Delete it?";await Task.Delay(2500,t);return "Done.";});
    Check(Lines(p,"Done.").Length==0,"No line over a question");
    p=new Popup();
    await p.Job("delete it",async t=>{await Task.Delay(1700,t);p.State(4,"Review");await Task.Delay(200,t);return "Done.";});
    Check(!p.voice.Did("ended","Thinking about it."),"A question ends the line at once");
});
Case("paused",async()=>{
    var p=new Popup();
    await p.Job("why",async t=>{await Task.Delay(700,t);p.pausedTask=new();await Task.Delay(2200,t);p.pausedTask=null;await Task.Delay(400,t);return "Because.";});
    Check(Lines(p,"Because.").Length==0,"Time in a pause doesn't count as work");
    p=new Popup{heard="and then"};
    var job=p.Job("why",t=>After(3000,"Because.",t));await Task.Delay(2200);
    Check(p.Captions.Count==0,"It waits while the person talks");p.heard="";await job;
    Check(Lines(p,"Because.").Length==1,"It comes when they are done");
});
Case("stopped",async()=>{
    var p=new Popup();var job=p.Job("why",t=>After(5000,"Because.",t));
    await Task.Delay(1900);p.EndTurn();await job;await Task.Delay(200);
    Check(p.voice.Did("cut","Thinking about it.") && !p.voice.Did("ended","Thinking about it."),"Stop ends the line at once");
    p=new Popup();job=p.Job("why",t=>After(5000,"Because.",t));
    await Task.Delay(1000);p.EndTurn();await job;await Task.Delay(1200);
    Check(p.Captions.Count==0 && p.voice.Log.Count==0,"No line after a stop");
    // A second request must not get the first one's line.
    p=new Popup();job=p.Job("why",t=>After(5000,"Because.",t));await Task.Delay(1000);p.EndTurn();
    await p.Job("how",t=>After(900,"So.",t));await Task.Delay(500);
    Check(Lines(p,"So.").Length==0,"No line of an older request over a new one");
});
Case("microphone",async()=>{
    var p=new Popup();var job=p.Job("why",t=>After(4500,"Because.",t));await Task.Delay(1000);
    Check(!p.Own("thinking about it"),"Before the line everything is the person");
    await Task.Delay(850);
    Check(p.Own("thinking about it",false) && p.Own("thinking about it"),"The microphone hears the line, and nothing happens");
    Check(p.Own("") && p.Stops==0 && p.session!=null,"A sound without words doesn't hold or stop the job");
    Check(p.Own("",false)==false,"An empty partial goes on as always");
    Check(!p.Own("open Chrome") ,"Other words get through");await Task.Delay(100);
    Check(p.voice.Did("cut","Thinking about it."),"and silence the line");
    await job;Check(p.voice.Did("ended","Because."),"The job goes on");
    p=new Popup{Decoded="Stop"};job=p.Job("why",t=>After(4000,"Because.",t));await Task.Delay(1900);
    Check(p.Own("") && p.Stops==1,"A short stop that had no words still stops");await job;
    p=new Popup();job=p.Job("why",t=>After(4500,"Because.",t));await Task.Delay(1900);
    Check(!p.Own("stop"),"Stop always gets through");await job;
    await Task.Delay(1300);Check(!p.Own("thinking about it"),"Later the same words are the person again");
});
Case("no voice",async()=>{
    var p=new Popup();p.voice.Broken=true;var job=p.Job("why",async t=>{await Task.Delay(2500,t);p.voice.Broken=false;return "Because.";});await job;
    Check(Lines(p,"Because.").Length==1 && p.voice.Did("ended","Because."),"A voice that fails on the line changes nothing else");
});
Case("in a game",async()=>{
    var p=new Popup{Playing=true};await p.Job("why",t=>After(2600,"Because.",t));
    Check(!p.voice.Did("asked","Thinking about it.") && p.voice.Did("ended","Because."),"Over a full-screen game only the answer is spoken, not the line before it");
});
Case("only shown answers",async()=>{
    var p=new Popup();await p.Job("copy it",t=>After(1900,"Copied.",t),read:false);await Task.Delay(900);
    Check(p.voice.Did("cut","Thinking about it.") && !p.voice.Did("asked","Copied."),"An answer that is only shown also ends the line");
});
OneThread.Run(()=>Task.WhenAll(cases.Select(async c=>{try{await c.Item2();}catch(Exception e){Check(false,c.Item1+": "+e);}})));
Console.WriteLine(failed==0?$"ALL {passed} PASSED":$"{failed} FAILED, {passed} passed");
return failed==0?0:1;
