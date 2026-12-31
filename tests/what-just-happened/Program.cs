using System.Drawing;
using DrewOrbit;

// "What just happened?" on made-up windows. They go through the same reading as real ones, from the controls and words on.
int failed=0,passed=0;
void Check(bool ok,string what){if(ok)passed++;else{failed++;Console.WriteLine("FAILED: "+what);}}
void Has(string? answer,string part,string what)=>Check(answer?.Contains(part)==true,what+" -> "+(answer??"(nothing)"));
void Not(string? answer,string part,string what)=>Check(answer?.Contains(part)!=true,what+" -> "+answer);
ScreenNotes.Control Text(string s,int row,string kind="Text",bool secret=false,string value="",int x=40)=>new(kind,s,value,"",secret,null,false,new(x,60+row*30,Math.Min(900,20+s.Length*9),20));
// A window of 1000 by 800 with one line under the other.
ScreenNotes Notes(string title,string[] lines,string[]? box=null,ScreenNotes.Control[]? more=null,string[]? drawn=null){
    var controls=lines.Select((l,i)=>Text(l,i)).ToList();
    if(box!=null){
        controls.Add(new("Window","","","",false,null,false,new(300,400,400,300),true));
        controls.AddRange(box.Select((l,i)=>new ScreenNotes.Control(i==box.Length-1?"Button":"Text",l,"","",false,null,false,new(320,430+i*40,340,24))));
    }
    controls.AddRange(more??[]);
    var words=(drawn??[]).SelectMany((l,i)=>{int x=40;return l.Split(' ').Select(w=>{var r=new Rectangle(x,60+i*30,w.Length*9,20);x+=w.Length*9+6;return new ScreenNotes.Word(w,r);});}).ToList();
    var (kept,places)=ScreenSecrets.Hide(controls,words);
    words=words.Where(w=>!places.Any(p=>p.IntersectsWith(w.Box))).ToList();
    return ScreenNotes.Build(title,new(0,0,1000,800),kept,words);
}
string[] page=["Quarterly report","Sales went up in March","Costs stayed the same","Next steps for the team"];
JustHappened Fresh(){return new(){On=true};}
void See(JustHappened j,long at,ScreenNotes n,nint window=1,nint program=1,string app="Notepad",bool own=false)=>j.Add(JustHappened.From(n,at,window,program,app,own));
const string Pop="what did that pop-up say?",Happened="What just happened?";

// ---- The words of the questions
foreach(var q in new[]{Pop,"What did the popup say","what did that dialog say just now","Godview, what did that little pop up say?","what was that pop-up","what was that popup about?","what did that pop-up say before it disappeared","read me that pop-up again","what was in that dialog box","what did the alert say a second ago","ok so what did that message box say"})
    Check(JustHappened.Read(q)==JustHappened.Asked.PopUp,"pop-up question: "+q);
foreach(var q in new[]{"what did that message say","what did that error say","what was that error","what did the warning say?","what did that notification say"})Check(JustHappened.Read(q)==JustHappened.Asked.Message,"message question: "+q);
foreach(var q in new[]{Happened,"what happened","wait, what just happened?","what happened just now","what just popped up","Hey Godview what just happened","what just appeared"})Check(JustHappened.Read(q)==JustHappened.Asked.Happened,"happened: "+q);
foreach(var q in new[]{"what happened in 1989","what happened to my file","what does that pop-up say","what did Anna say","close that pop-up","what did you just do","why did that pop-up come up","what did the message from Tom say","what happened with the Titanic","what is a pop-up","click the pop-up","what did the email say","what was that song","search for what just happened","type what just happened","don't tell me what just happened"})
    Check(JustHappened.Read(q)==JustHappened.Asked.No,"another question: "+q);

// ---- Off
{var j=new JustHappened();See(j,1000,Notes("a - Notepad",page));Check(j.Count==0,"off keeps nothing");Check(j.Answer(Pop,2000)==null && j.Answer(Happened,2000)==null,"off changes no answer");}
// ---- A message box of its own that is gone again
{
    var j=Fresh();See(j,1000,Notes("Report - Notepad",page));
    See(j,5000,Notes("Notepad",["Do you want to save changes to Report?","Your changes will be lost."],more:[Text("Save",5,"Button"),Text("Cancel",5,"Button",x:300)]),2,1,"Notepad",true);
    Has(j.Answer(Pop,7000),"It is still there","open box");
    See(j,9000,Notes("Report - Notepad",page));
    var a=j.Answer(Pop,12000);
    Has(a,"Do you want to save changes to Report? Your changes will be lost.","words of the box");Has(a,"It closed 3 seconds ago","when it closed");Not(a,"Cancel","buttons are no words of it");
    Has(j.Answer(Happened,12000),"Do you want to save","what just happened tells the box");
    Has(j.Answer("what did that message say",12000),"Do you want to save","message is a box too");
    j.Fade(38999);Has(j.Answer(Pop,38999),"Do you want","just under 30 seconds");
    Has(j.Answer(Pop,39000),"I saw no pop-up","after 30 seconds it is forgotten");
    j.Fade(39000);Check(j.Count==1,"only the present window is left: "+j.Count);
}
// ---- A box drawn into the page
{
    var j=Fresh();See(j,1000,Notes("Shop - Google Chrome",page),app:"Chrome");
    See(j,4000,Notes("Shop - Google Chrome",page,["Your basket is empty","Add something first","OK"]),app:"Chrome");
    See(j,6000,Notes("Shop - Google Chrome",page),app:"Chrome");
    var a=j.Answer(Pop,10000);Has(a,"Your basket is empty. Add something first.","box in the page");Has(a,"closed 4 seconds ago","its end");Not(a,"Quarterly","not the page behind it");
}
// ---- Text that shows up for a moment and tells Windows nothing
{
    var j=Fresh();See(j,1000,Notes("Chat",[],drawn:page),app:"Discord");
    See(j,3000,Notes("Chat",[],drawn:[..page,"Message could not be sent"]),app:"Discord");
    See(j,5000,Notes("Chat",[],drawn:page),app:"Discord");
    var a=j.Answer(Pop,8000);Has(a,"no separate pop-up","says that it was no pop-up");Has(a,"Message could not be sent","drawn text");Has(a,"gone again","gone again");
    Has(j.Answer(Happened,8000),"Message could not be sent","happened, drawn text");
}
// ---- Nothing new
{
    var j=Fresh();See(j,1000,Notes("Clock",[..page,"12:01:05"]));See(j,2000,Notes("Clock",[..page,"12:01:06"]));See(j,3000,Notes("Clock",[..page,"12:01:07"]));
    Check(j.Count==1,"a clock is nothing new");Check(j.Answer(Happened,4000)==null,"nothing new, the ordinary answer");Has(j.Answer(Pop,4000),"I saw no pop-up","no pop-up, said honestly");
    Check(j.Answer("what did that message say",4000)==null,"a message may be on the page");
    Has(Fresh().Answer(Pop,4000),"wasn’t looking","nothing seen at all");
    // The text reader takes one letter for another.
    var o=Fresh();See(o,1000,Notes("x",[],drawn:page));See(o,2000,Notes("x",[],drawn:["Quarterly rep0rt","Sales went up in Narch","Costs stayed the sarne","Next steps for the team"]));
    Check(o.Answer(Happened,3000)==null,"misread letters are nothing new -> "+o.Answer(Happened,3000));
}
// ---- Another program, another page, scrolled
{
    var j=Fresh();See(j,1000,Notes("Report - Notepad",page));See(j,4000,Notes("Mails - Outlook",["Inbox","From Anna"]),5,5,"Outlook");
    Has(j.Answer(Happened,6000),"Outlook came to the front 2 seconds ago, with “Mails”","another program");
    Not(j.Answer(Pop,6000),"said","a program is no pop-up");
    var k=Fresh();See(k,1000,Notes("News - Google Chrome",page),app:"Chrome");See(k,4000,Notes("Weather - Google Chrome",["Rain today","Sun tomorrow"]),app:"Chrome");
    Has(k.Answer(Happened,5000),"Chrome went to “Weather”","another page");
    var s=Fresh();See(s,1000,Notes("x",page));See(s,4000,Notes("x",["Alpha beta gamma","Delta epsilon","Zeta eta theta","Iota kappa","Lambda my ny","Omikron pi rho"]));
    Has(s.Answer(Happened,5000),"Most of what Notepad shows changed","scrolled");
}
// ---- GODVIEW did it itself
{
    var j=Fresh();See(j,1000,Notes("Report - Notepad",page));See(j,4000,Notes("Mails - Outlook",["Inbox"]),5,5,"Outlook");
    Check(j.Answer(Happened,6000,3500)==null,"its own step is told the ordinary way");
    See(j,7000,Notes("Outlook",["Outlook could not connect"]),6,5,"Outlook",true);
    Has(j.Answer(Happened,9000,3500),"could not connect","a box after its own step is news");
    Check(j.Answer(Happened,60000,3500)==null,"a box from a minute ago did not just happen");Has(j.Answer(Pop,60000,3500),"It is still there","but it can still be read");
}
// ---- What must stay out
{
    void Out(string secret,ScreenNotes n,bool own,string what,bool left=false){
        var j=Fresh();See(j,1000,Notes("Mail",page));See(j,3000,n,own?2:1,1,"Mail",own);
        var kept=JustHappened.From(n,3000,2,1,"Mail",own,left);
        Check(!string.Join("\n",kept.Lines.Concat(kept.Box??[]).Append(kept.Title)).Contains(secret),"kept: "+what);
        Not(j.Answer(Pop,4000),secret,what);Not(j.Answer(Happened,4000),secret,what);
        Check(kept.Hidden,"says that something was left out: "+what);
    }
    Out("482913",Notes("Mail",["Your verification code is 482913"]),true,"code of six");
    Out("4821",Notes("Mail",["Use code 4821 to sign in"]),true,"code of four");
    Out("G7-KQ2x9",Notes("Mail",["Your login code: G7-KQ2x9"]),true,"code with letters");
    Out("5521",Notes("Mail",["Enter this on your phone","5521"]),true,"a code alone");
    Out("4111",Notes("Mail",["Card 4111 1111 1111 1111 was charged"]),true,"card number");
    Out("hunter",Notes("Mail",["Your new password: hunter"]),true,"password in a sentence");
    Out("anna@",Notes("Mail",["Signed in as anna@example.com"]),true,"mail address");
    Out("Tr0ub4dor",Notes("Mail",page,more:[Text("Password",6),Text("",7,"Edit",value:"Tr0ub4dor&3")]),false,"shown password");
    Out("sk-abc",Notes("Mail",["sk-abcdef1234567890abcd"]),true,"a key");
    Out("482913",Notes("482913 is your code",["Hello there"]),true,"code in the title");
    // A secret made of ordinary words, on the same line or below. The first three are the reviewer's.
    Out("Tulip",Notes("Mail",["Your new password is:","Tulip-Regen"]),true,"password under its label");
    Out("eight",Notes("Mail",["Your PIN is four four eight two"]),true,"spelled PIN");
    Out("river",Notes("Mail",["Write down these words: river apple stone moon tiger"]),true,"recovery words");
    Out("Tulip",Notes("Mail",["Your new password is","Tulip Regen"]),true,"no colon");
    Out("Tulip",Notes("Mail",["Wi-Fi password for Guest","Tulip"]),true,"password for something");
    Out("Tulip",Notes("Mail",["The passphrase is Tulip Regen Haus"]),true,"passphrase in words");
    Out("tiger",Notes("Mail",["Recovery phrase","river apple","stone moon","tiger"]),true,"phrase over several lines");
    Out("tiger",Notes("Mail",["Write down these 12 words in order.","1 river","2 apple","3 tiger","Keep them in a safe place at home"]),true,"numbered words");
    Out("nine",Notes("Mail",["Enter the PIN nine-one-one-two on the TV"]),true,"spelled with hyphens");
    Out("Tulip",Notes("Mail",[],drawn:["Your new password is:","Tulip-Regen"]),true,"drawn words",true);
    Out("Regen",Notes("Mail",["Tu contraseña es:","Regen"]),true,"in Spanish");
    // What is no secret stays.
    foreach(var l in new[]{"Update failed with error code 0x80070005","Setup ended with exit code 1603","Copied 12 files in 2026","Meeting at 10:45pm in Room B12","Your download of report-v2.pdf is done","Your password is incorrect","The password must have 8 characters","Your PIN was changed","Your password is not saved yet","Room one two three is free now","These words are too long"}){
        var j=Fresh();See(j,1000,Notes("Setup",page));See(j,3000,Notes("Setup",[l]),2,1,"Setup",true);
        Has(j.Answer(Pop,4000),l,"no secret");Not(j.Answer(Pop,4000),"left something out","no secret: "+l);
    }
}
// ---- Look away, off, limits
{
    var j=Fresh();See(j,1000,Notes("a",page));See(j,2000,Notes("b",["Hello box"]),2,1,own:true);j.Forget();Check(j.Count==0,"look away forgets at once");Has(j.Answer(Pop,2500),"wasn’t looking","after looking away");
    See(j,3000,Notes("a",page));j.On=false;j.On=true;Check(j.Count==0,"switched off forgets at once");
    See(j,4000,Notes("a",page));j.Left(5000);j.Fade(34999);Check(j.Count==1,"left, still kept");j.Fade(35000);Check(j.Count==0,"left, forgotten after 30 seconds without a new look");
    for(int i=0;i<500;i++)See(j,40000+i*10,Notes("w",["Line number "+(char)('a'+i%26)+(char)('a'+i/26)+" of many things"]),i,i);Check(j.Count<=40,"never more than 40 looks");
    var big=JustHappened.From(Notes("w",Enumerable.Range(0,20).Select(i=>new string((char)('a'+i),900)).ToArray()),1,1,1,"x",false);Check(big.Lines.All(l=>l.Length<=301),"long lines are cut");
}
Console.WriteLine($"{passed} passed, {failed} failed");
return failed==0?0:1;
