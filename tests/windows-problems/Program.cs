using DrewOrbit;

// Pure checks of problem recognition and the ask-first rule. Nothing is opened or changed.
int passed=0,failed=0;
void Check(bool ok,string name){
    if(!ok){Console.WriteLine("FAIL "+name);failed++;return;}
    Console.WriteLine("PASS "+name);passed++;
}
var all=WindowsProblems.All.Value;
Check(all.Length==15 && all.Select(p=>p.Id).Distinct().Count()==15,"15 problems");
var known=WindowsSettings.Pages.Value.Select(p=>p.Uri).ToHashSet();
string[] acts=["unmute","wifi-restart","bluetooth-restart"];
Check(all.SelectMany(p=>p.Steps).All(s=>s.Page==null || known.Contains(s.Page)),"every page is in the Settings list");
Check(all.SelectMany(p=>p.Steps).All(s=>s.Act==null || acts.Contains(s.Act)),"no action beyond unmute and radio restart");
Check(all.SelectMany(p=>p.Steps).Where(s=>s.Act?.EndsWith("restart")==true).All(s=>s.AsksFirst),"a radio restart asks first");
foreach(var step in all.SelectMany(p=>p.Steps).Where(s=>!s.AsksFirst))
    Check(!System.Text.RegularExpressions.Regex.IsMatch(step.Do,@"(?i)\b(?:delete|uninstall|reset|empty|remove|close|end|restart|reinstall|forget|cancel)\b(?! the file in)"),"unasked step closes or deletes nothing: "+step.Do[..Math.Min(45,step.Do.Length)]);

string Id(string text)=>WindowsProblems.Match(text)?.Id??"";
foreach(var (text,id) in new[]{
    ("my wifi isn't working","wifi"),("the internet is down","wifi"),("Wi-Fi keeps dropping","wifi"),("why isn't my wifi working","wifi"),("why won't my printer print","print-stuck"),("why is my pc so slow","slow-pc"),("I'm connected but nothing loads","wifi"),("fix my internet","wifi"),
    ("there's no sound","no-sound"),("I can't hear anything","no-sound"),("my speakers stopped working","no-sound"),("the sound doesn't work","no-sound"),
    ("bluetooth isn't working","bluetooth"),("my headphones won't connect","bluetooth"),("my headset keeps disconnecting","bluetooth"),
    ("nobody can hear me","mic-not-working"),("my microphone is not working","mic-not-working"),("my printer won't print","print-stuck"),("the print job is stuck","print-stuck"),
    ("windows update is stuck","windows-update"),("windows won't update","windows-update"),("my disk is almost full","disk-full"),("I'm running out of space","disk-full"),
    ("my computer is so slow","slow-pc"),("my pc keeps freezing","slow-pc"),("chrome is frozen","app-frozen"),("photoshop is not responding","app-frozen"),
    ("discord won't open","app-broken"),("the game keeps crashing","app-broken"),("it says the file is in use","file-in-use"),("I can't delete this file","file-in-use"),
    ("my second monitor isn't showing","monitor"),("the monitor says no signal","monitor"),("my webcam is black","camera"),("my camera isn't working","camera"),("repair windows","corrupted-files")})
    Check(Id(text)==id,$"{text} -> {id} (was '{Id(text)}')");
foreach(var text in new[]{
    "turn off wifi","open sound settings","what is wifi","explain why wifi is not working in planes","my wifi was down yesterday","play a video about broken printers","search for wifi not working",
    "if the wifi is down call me","my friend's camera isn't working","the wifi is working","is the internet down","type my printer is broken","I fixed my wifi","mute the sound","full screen","this page won't load",
    "write an email that my camera isn't working","\"no sound\"","no","next","the slow song","don't fix my wifi","my essay is not working for me"})
    Check(Id(text)=="","left alone: "+text+" (was '"+Id(text)+"')");

// Walk every list both ways. A step that asks first must never run without a yes.
foreach(var problem in all){
    var fix=new WindowsFix(problem);
    var turn=fix.Start();int shown=1;
    while(!turn.Ended){
        Check(turn.Run==null || !turn.Run.AsksFirst,$"{problem.Id} step {shown} doesn't run unasked");
        if(fix.Asking)Check(WindowsSettings.Words(turn.Text).Split(' ').All(w=>w is not("yes" or "yeah" or "sure" or "ok" or "okay" or "confirm" or "approve")) &&
            problem.Steps[shown-1].Warn is {} w && turn.Text.Contains(w),$"{problem.Id} step {shown} warns and can't approve itself");
        turn=fix.Reply(fix.Asking?"no":"next")!;shown++;
    }
    Check(shown==problem.Steps.Length+1 && fix.Reply("yes")==null,problem.Id+" ends");
    fix=new WindowsFix(problem);turn=fix.Start();
    for(int i=0;i<problem.Steps.Length;i++){
        if(fix.Asking){
            Check(turn.Run==null && fix.Reply("what is the weather")==null && fix.Asking,$"{problem.Id} step {i+1} ignores other talk");
            var yes=fix.Reply("yes")!;
            Check(yes.Run==problem.Steps[i],$"{problem.Id} step {i+1} runs after yes");
            Check(fix.Reply("repeat")!.Run==null,$"{problem.Id} step {i+1} isn't repeated by saying it again");
        }else Check(turn.Run==problem.Steps[i],$"{problem.Id} step {i+1} is shown");
        turn=fix.Reply("it still doesn't work")!;
    }
}
var wifi=new WindowsFix(all.First(p=>p.Id=="wifi"));wifi.Start();
Check(wifi.Resume() is {Run:null} && wifi.Asking,"coming back asks again");
Check(wifi.Reply("okay") is {Run:null} && wifi.Asking,"okay doesn’t approve a question");
Check(wifi.Reply("yes")!.Run?.Act=="wifi-restart" && wifi.Reply("okay") is {Run:null,Ended:false},"yes approves once, then okay only acknowledges");
Check(wifi.Reply("yes")!.Ended,"yes after the check means fixed");
var sound=new WindowsFix(all.First(p=>p.Id=="no-sound"));sound.Start();
Check(sound.Reply("open notepad")==null && sound.Reply("that worked")!.Ended,"other requests pass through, and a fix closes the list");
Console.WriteLine($"Windows problem checks: {passed} passed, {failed} failed.");
return failed==0?0:1;
