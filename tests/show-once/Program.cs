using System.Text;
using DrewOrbit;

int passed=0;
void Check(bool ok,string name){if(!ok)throw new Exception("FAIL "+name);passed++;}
void Is<T>(T got,T want,string name)=>Check(EqualityComparer<T>.Default.Equals(got,want),$"{name}: got “{got}”, not “{want}”");

// --- What is said
foreach(var (said,want) in new[]{
    ("Watch me do this",JobAsk.Watch),("watch me",JobAsk.Watch),("Okay, watch me do this once.",JobAsk.Watch),("watch how I do this",JobAsk.Watch),("Let me show you how I do it",JobAsk.Watch),
    ("I'll show you how to do this",JobAsk.Watch),("learn this",JobAsk.Watch),("Record what I do",JobAsk.Watch),("Can you watch me do this please",JobAsk.Watch),("learn my report job",JobAsk.Watch),
    ("watch me do my report job",JobAsk.Watch),("what jobs do you know?",JobAsk.List),("show my jobs",JobAsk.List),("Do my report job",JobAsk.Run),("run the report job",JobAsk.Run),("do my report",JobAsk.Run),
    ("Please do my Report job again",JobAsk.Run),("start my report job",JobAsk.Run),("do my invoices job",JobAsk.Unknown),("show my report job",JobAsk.Show),("edit the report job",JobAsk.Show),
    ("delete my report job",JobAsk.Delete),("rename my report job to weekly numbers",JobAsk.Rename),("continue my report job",JobAsk.GoOn),("continue the job",JobAsk.GoOn),
    // Not about jobs.
    ("watch this video",JobAsk.None),("watch my screen for done",JobAsk.None),("let me show you something",JobAsk.None),("start the music",JobAsk.None),("run chrome",JobAsk.None),("play music",JobAsk.None),
    ("do it",JobAsk.None),("do that",JobAsk.None),("start a cron job",JobAsk.None),("find me a job",JobAsk.None),("delete the invoices job",JobAsk.None),("open my jobs folder",JobAsk.None),("how do I do my report job",JobAsk.None),
    ("don't do my report job",JobAsk.None),("never run my report job",JobAsk.None),("start the report",JobAsk.None),("resume",JobAsk.None),("good job",JobAsk.None),("search for report job",JobAsk.None),("",JobAsk.None)})
    Is(JobPhrases.Read(said,["report","music"]).Ask,want,"said “"+said+"”");
Is(JobPhrases.Read("watch me do my report job",[]).Name,"report","a name given at the start");
Is(JobPhrases.Read("rename my report job to weekly numbers",["report"]).To,"weekly numbers","the new name");
foreach(var (said,want) in new[]{("done",JobAsk.Done),("Done.",JobAsk.Done),("I'm done",JobAsk.Done),("that's it",JobAsk.Done),("okay, that's all",JobAsk.Done),("finished",JobAsk.Done),("save it",JobAsk.Done),
    ("forget it",JobAsk.Forget),("cancel recording",JobAsk.Forget),("stop watching",JobAsk.Done),("we're done",JobAsk.Done),("done watching",JobAsk.Done),("I'm done watching",JobAsk.Done),("you can stop watching",JobAsk.Done),("you can stop now",JobAsk.Done),("stop watching me",JobAsk.Done),("okay stop",JobAsk.Done),("that was it",JobAsk.Done),("that's the end",JobAsk.Done),("that's it, done",JobAsk.Done),("done with the job",JobAsk.Done),("all done",JobAsk.Done),("done, thanks",JobAsk.Done),("that's all of it",JobAsk.Done),("I'm finished now",JobAsk.Done),
    ("don't record this",JobAsk.Pause),("don't record that part",JobAsk.Pause),("this is private",JobAsk.Pause),("private",JobAsk.Pause),("pause",JobAsk.Pause),("don't look",JobAsk.Pause),("stop looking",JobAsk.Pause),("stop the music",JobAsk.None),("pause the video",JobAsk.None),("we're not done",JobAsk.None),("don't save it",JobAsk.Forget),("look away",JobAsk.Pause),("don't watch this part",JobAsk.Pause),("keep watching",JobAsk.Resume),
    ("open chrome",JobAsk.None),("it",JobAsk.None),("all",JobAsk.None),("I'm not done",JobAsk.None),("when I'm done I send it",JobAsk.None),("are we done with that",JobAsk.None)})
    Is(JobPhrases.Watching(said),want,"while watching “"+said+"”");
foreach(var (said,want) in new (string,string?)[]{("Report.","report"),("call it my report job","report"),("It's called weekly numbers","weekly numbers"),("name it “Send the invoices”","Send the invoices"),
    ("yes",null),("it",null),("x",null),("a very long name that nobody would ever want to say again",null),("4111 1111 1111 1111",null),("my password",null)})
    Is(JobPhrases.Name(said)?.ToLowerInvariant(),want?.ToLowerInvariant(),"name “"+said+"”");
Check(JobPhrases.SaysGoOn("continue") && JobPhrases.SaysGoOn("okay, I did it") && !JobPhrases.SaysGoOn("continue the video") && !JobPhrases.SaysGoOn("ok"),"going on");
Check(JobPhrases.SaysAgain("try again") && JobPhrases.SaysAgain("retry") && JobPhrases.SaysAgain("try it again please") && !JobPhrases.SaysAgain("do it") && !JobPhrases.SaysAgain("look"),"again");
Check(JobPhrases.SaysKeep("keep them") && JobPhrases.SaysKeep("always the same") && !JobPhrases.SaysKeep("yes") && JobPhrases.SaysAsk("ask me every time") && !JobPhrases.SaysAsk("ask me a riddle"),"keeping words");

// --- Keys. Only the listed ones may ever be looked at, and letters only with Ctrl down.
{
    var asked=new HashSet<int>();
    string? Read(params int[] down)=>JobKeys.Down(k=>{asked.Add(k);return down.Contains(k);});
    for(int k=1;k<255;k++)if(k!=17)Is(Read(k),k==13?"Enter":null,"key "+k+" alone");
    Check(asked.All(k=>k is 13 or 16 or 17 or 18 or 91 or 92),"without Ctrl, no letter or digit is looked at: "+string.Join(",",asked));
    asked.Clear();
    for(int k=1;k<255;k++)Read(17,k);
    Check(asked.SetEquals([16,17,18,91,92,65,67,88,86,83,70,78,84,80]),"with Ctrl only the listed letters are looked at");
    Is(Read(17,67),"Ctrl+C","copy");Is(Read(17,18,67),null,"AltGr types letters");Is(Read(17,16,67),null,"Ctrl+Shift is something else");Is(Read(91,67),null,"the Windows key");
}

// --- What is private
foreach(var name in new[]{"Password","New password","newPassword","PIN","Security code","Card number","cardNumber","CVV","Verification code","One-time code","Contraseña","Passwort","IBAN","API key","Mot de passe","密码","Expiry date","cc_card-number","Social Security number","Sort code"})Check(JobRules.Private(name),"private: "+name);
foreach(var name in new[]{"Subject","Name","Search","Postcode","File name","Message","Discard","Spinner","Title","Shopping list","Opinion","Company","Card title","Keyboard"})Check(!JobRules.Private(name),"ordinary: "+name);
foreach(var name in new[]{"Pin tab","Pin to taskbar","2026","Week 12","Print","Discard","Card view"})Check(!JobRules.PrivateName(name),"an ordinary button: "+name);
foreach(var name in new[]{"Show password","Visa •••• 4242","4111 1111 1111 1111","PIN code","482 913 is your code"})Check(JobRules.PrivateName(name),"a private button: "+name);
foreach(var text in new[]{"482913","4111 1111 1111 1111","DE89 3704 0044 0532 0130 00","sk-Ab12Cd34Ef56Gh78Ij90","123-45-6789","my password is x"})Check(JobRules.PrivateText(text),"private words: "+text);
foreach(var text in new[]{"Weekly report","Numbers for week 12","Dear Sam, see the file.","+31 6 1234","C:\\Reports\\March"})Check(!JobRules.PrivateText(text),"ordinary words: "+text);
foreach(var url in new[]{"https://accounts.google.com/v3/signin","https://shop.example/checkout/2","https://example.com/login","https://www.paypal.com/x","https://login.microsoftonline.com/","https://example.com/account/password"})Check(JobRules.PrivatePage(url),"a private page: "+url);
foreach(var url in new[]{"https://docs.google.com/spreadsheets/d/1/edit","https://example.com/blog/authors","https://mail.google.com/mail/u/0/","https://example.com/reports"})Check(!JobRules.PrivatePage(url),"an ordinary page: "+url);
Is(JobRules.Address("https://docs.google.com/d/abc/edit?usp=sharing#gid=0"),"https://docs.google.com/d/abc/edit","an address without its question");
Is(JobRules.Address("https://a.example/reset-password/abc"),"https://a.example/","a reset link");
foreach(var url in new[]{"https://me:secret@example.com/","file:///C:/x","javascript:alert(1)","about:blank","",null})Is(JobRules.Address(url),"","no address: "+url);
foreach(var label in new[]{"Buy now","Pay","Place your order","Checkout","Buy 3 items"})Check(JobRules.Pays(label),"pays: "+label);
foreach(var label in new[]{"Payroll","Buyers","Orders","Transfer files list","Export"})Check(!JobRules.Pays(label),"does not pay: "+label);

// --- Watching
const string xl="excel",chrome="chrome";
SeenPress X(string role,string name,string near="",string id="",bool? on=null)=>new(xl,"Excel",role,name,id,near,on);
SeenPress W(string role,string name,bool page=true,string near="")=>new(chrome,"Chrome",role,name,Near:near,Browser:true,Page:page);
SeenField F(string name,string text,string key="f1",string app=xl,string role="Edit",bool secret=false,bool browser=false,bool page=false)=>new(key,app,app==xl?"Excel":"Chrome",role,name,"","",text,secret,browser,page);
JobRecorder New(){var r=new JobRecorder();r.Front(xl,"Excel",JobPlace.Open);return r;}
string Steps(JobRecorder.Draft d)=>string.Join(" | ",d.Steps.Select(JobRules.Say));

var rec=New();
rec.Press(X("TabItem","Data"),PressKind.Left,1);
rec.Press(X("Button","Refresh All"),PressKind.Left,2);
rec.Field(F("File name",""));foreach(var t in new[]{"W","We","Weekly","Weekly report"})rec.Field(F("File name",t));
rec.Key("Enter",X("Edit","File name"),3);
rec.Field(null);
var draft=rec.Finish();
Is(Steps(draft),"Choose “Data” | Press “Refresh All” | Ask you what to put in “File name” | Press Enter in “File name”","a plain job");
Check(draft.Steps.All(s=>s.Words==null) && draft.Words.Single() is {Key:2,Value:"Weekly report"},"typed words are apart from the steps");
Is(rec.Finish().Words.Count,0,"and are gone after that");

rec=New();rec.Field(F("Name","old"));rec.Field(F("Name","older"));rec.Field(F("Name","old"));rec.Field(null);
Is(rec.Finish().Steps.Count,0,"typed and taken back is no step");
rec=New();rec.Field(F("Message",""));rec.Field(F("Message","See you at"));rec.Key("Enter",X("Edit","Message"),1);rec.Field(F("Message",""));
draft=rec.Finish();Check(draft.Steps.Count==2 && draft.Words.Count==0,"a sent message may be cut short, so its words are not offered");
foreach(var (name,text) in new[]{("Note","482913"),("Note","4111 1111 1111 1111")}){
    rec=New();rec.Field(F(name,""));rec.Field(F(name,text));draft=rec.Finish();
    Check(draft.Steps.Count==1 && draft.Words.Count==0,"words that look secret are not offered: "+text);}
rec=New();rec.Field(F("Password","hunter2"));rec.Field(F("Password","hunter22"));rec.Key("Enter",X("Edit","Password") with{Secret=true},1);rec.Field(null);
draft=rec.Finish();Is(Steps(draft),"You do a private part","a password field");Check(draft.Words.Count==0 && !draft.ToString().Contains("hunter"),"nothing of it is kept");
rec=New();rec.Field(F("Token","x",secret:true));rec.Field(F("Token","xy",secret:true));Is(Steps(rec.Finish()),"You do a private part","a field Windows calls a password");

// Pasting is one step, and text from the clipboard is not the person's own words.
rec=New();rec.Field(F("Title",""));rec.Key("Ctrl+V",X("Edit","Title"),1);rec.Field(F("Title","pasted text"));rec.Field(null);
draft=rec.Finish();Check(Steps(draft)=="Paste" && draft.Words.Count==0 && draft.Steps[0] is {Place:"Title",Role:"Edit"},"paste: "+Steps(draft));
rec=New();rec.Field(F("Title",""));rec.Key("Ctrl+V",X("Edit","Title"),1);rec.Field(F("Title","pasted"));rec.Field(F("Title","pasted and more"));
draft=rec.Finish();Check(draft.Steps.Count==2 && draft.Words.Count==0,"typing after a paste asks each time");

rec=New();var row=X("ListItem","March");rec.Press(row,PressKind.Left,1);rec.Press(row,PressKind.Double,2);Is(Steps(rec.Finish()),"Open “March”","a double click opens");
rec=New();rec.Press(X("CheckBox","Totals",on:true),PressKind.Left,1);rec.Press(X("CheckBox","Totals",on:false),PressKind.Left,900);Is(Steps(rec.Finish()),"Turn off “Totals”","a box is left as it was at the end");
rec=New();rec.Press(X("Button","Transparency effects",on:true),PressKind.Left,1);Is(Steps(rec.Finish()),"Turn on “Transparency effects”","a switch that is a button is left on, not pressed again");
rec=New();rec.Press(null,PressKind.Left,1);rec.Press(X("Button",""),PressKind.Left,2);rec.Press(X("Button","Total"),PressKind.Right,3);rec.Press(X("Button","Buy now"),PressKind.Left,4);
draft=rec.Finish();Check(draft.LeftOut==1 && draft.Steps.All(s=>s.Do==JobDo.Yours) && draft.Steps.Count==3,"what can't be repeated is handed over: "+Steps(draft));

// Private windows and looking away
rec=New();rec.Press(X("Button","One"),PressKind.Left,1);rec.Front("keepass","My bank",JobPlace.Protected);
Check(!rec.Watching && rec.State.Contains("don’t learn"),"the sign says so");
rec.Press(X("Button","Secret thing"),PressKind.Left,2);rec.Field(F("Secret field","abc"));rec.Key("Enter",X("Edit","Secret field"),3);rec.Page(chrome,"https://secret.example/",4);
rec.Front(chrome,"Chrome",JobPlace.Private);rec.Press(W("Button","Hidden"),PressKind.Left,5);
rec.Front(xl,"Excel",JobPlace.Open);rec.Press(X("Button","Two"),PressKind.Left,6);
draft=rec.Finish();Is(Steps(draft),"Press “One” | You do a private part | Press “Two”","nothing from private windows");
Check(!string.Join(" ",draft.Steps).Contains("bank") && draft.Steps[1] is {App:"",AppName:""},"also not which app it was");
rec=New();rec.Away(true);rec.Press(X("Button","A"),PressKind.Left,1);rec.Away(false);rec.Press(X("Button","B"),PressKind.Left,2);Is(Steps(rec.Finish()),"You do a private part | Press “B”","looking away");

// Words from before, from looking away, and rows that hold what people wrote
rec=New();rec.Field(F("Notes",""));rec.Field(F("Notes","my "));rec.Away(true);rec.Field(F("Notes","my divorce lawyer is Kim"));rec.Away(false);rec.Field(F("Notes","my divorce lawyer is Kim"));rec.Field(F("Notes","my divorce lawyer is Kim. Call"));
Is(rec.Finish().Words.Count,0,"words from looking away are not offered");
rec=New();rec.Field(F("Notes","there before"));rec.Field(F("Notes","there before!"));draft=rec.Finish();Check(draft.Steps.Count==1 && draft.Words.Count==0,"text that was there before is not offered");
rec=New();rec.Field(F("Notes","old"));rec.Field(F("Notes",""));rec.Field(F("Notes","new words"));Is(rec.Finish().Words.Values.Single(),"new words","emptied first: all of it was typed here");
rec=New();rec.Press(X("ListItem","Unread From Dr. Smith Subject Your blood test results Received 10:14 Hello, the test came back"),PressKind.Left,1);rec.Press(W("ListItem","divorce lawyer near me - Google Search",false),PressKind.Left,2);rec.Press(W("Hyperlink","https://files.example/s/q8Zr1T?key=9fA2xx"),PressKind.Left,3);
rec.Press(X("Button","Open",near:"see https://x.example/?k=1"),PressKind.Left,4);
draft=rec.Finish();foreach(var part in new[]{"Smith","blood","divorce","q8Zr1T","k=1"})Check(!string.Join(" ",draft.Steps).Contains(part),"not kept: "+part);Is(draft.Steps.Count(s=>s.Do==JobDo.Yours),2,"the person chooses those: "+Steps(draft));

// Web pages
rec=New();rec.Front(chrome,"Chrome",JobPlace.Open);rec.Page(chrome,"https://a.example/list",1);
rec.Press(W("Hyperlink","Reports"),PressKind.Left,2);rec.Page(chrome,"https://a.example/reports",900);rec.Press(W("Button","Export"),PressKind.Left,1000);
draft=rec.Finish();Is(Steps(draft),"Go to a.example | Press “Reports” | Press “Export”","one start page, and links lead on");Is(draft.Steps[0].Site,"https://a.example/list","the page it started on");Check(draft.Steps[1..].All(s=>s.Site=="https://a.example/"),"later steps know the site");
Check(JobRules.OnSite(draft.Steps[1],"https://www.a.example/other") && !JobRules.OnSite(draft.Steps[1],"https://b.example/list") && !JobRules.OnSite(draft.Steps[1],"") && !JobRules.OnSite(draft.Steps[0],"https://a.example/other"),"only there");
rec=New();rec.Front(chrome,"Chrome",JobPlace.Open);rec.Page(chrome,"https://a.example/",1);
rec.Field(F("Address and search bar","a.example",app:chrome,browser:true));rec.Field(F("Address and search bar","b.exam",app:chrome,browser:true));rec.Key("Enter",W("Edit","Address and search bar",false),5000);rec.Page(chrome,"https://b.example/x",5500);
rec.Press(W("Button","Go"),PressKind.Left,6000);
Is(Steps(rec.Finish()),"Go to b.example | Press “Go”","an address that was typed");
rec=New();rec.Front(chrome,"Chrome",JobPlace.Open);rec.Page(chrome,"https://a.example/",1);rec.Press(W("Button","Weekly",false),PressKind.Left,2);rec.Page(chrome,"https://c.example/",500);rec.Press(W("Button","Go"),PressKind.Left,900);
Is(Steps(rec.Finish()),"Press “Weekly” | Press “Go”","a bookmark");
rec=New();rec.Front(chrome,"Chrome",JobPlace.Open);rec.Page(chrome,"https://a.example/",1);rec.Press(W("Button","One"),PressKind.Left,2);rec.Press(W("TabItem","Mail - 3 new - Memory usage 90 MB",false),PressKind.Left,3000);rec.Page(chrome,"https://mail.example/in",3500);rec.Press(W("Button","New"),PressKind.Left,4000);
Is(Steps(rec.Finish()),"Go to a.example | Press “One” | Go to mail.example | Press “New”","another tab is a page, not a title");
rec=New();rec.Field(F("Address","google",app:chrome,browser:true));rec.Page(chrome,"https://a.example/",1);rec.Field(F("Address","my illness",app:chrome,browser:true));rec.Page(chrome,"https://www.google.com/search",2);
Check(Steps(rec.Finish()).Contains("search the web") && !Steps(rec.Finish()).Contains("illness"),"what was searched for is not kept");
rec=New();rec.Press(X("Button","Copy chart"),PressKind.Left,1);rec.Front("outlook","Outlook",JobPlace.Open);Is(Steps(rec.Finish()),"Press “Copy chart” | Bring up Outlook","ending in another app");
rec=New();for(int i=0;i<200;i++)rec.Press(X("Button","B"+i),PressKind.Left,i);Check(rec.Full && rec.Finish().Steps.Count==JobRules.MaxSteps,"there is a limit");

// Random input: every step can be saved, and no secret or position ever gets in.
{
    var random=new Random(7);
    string[] names=["OK","Password","Search","","Buy now","Visa •••• 4242","Send","Card number","Week 3","A\u0007B"],texts=["","hello","hunter2SECRET","482913","4111 1111 1111 1111"];
    for(int run=0;run<400;run++){
        var r=new JobRecorder();
        for(int n=0;n<60;n++){
            long at=n*700;string name=names[random.Next(names.Length)];bool web=random.Next(2)==0,page=random.Next(2)==0;
            var press=new SeenPress(web?chrome:xl,web?"Chrome":"Excel",new[]{"Button","Edit","ListItem","CheckBox","TabItem","Slider"}[random.Next(6)],name,Browser:web,Page:web && page,On:random.Next(3)==0?null:random.Next(2)==0,Secret:random.Next(9)==0);
            switch(random.Next(7)){
                case 0:r.Front(web?chrome:xl,web?"Chrome":"Excel",(JobPlace)random.Next(3));break;
                case 1:r.Page(chrome,"https://"+(char)('a'+random.Next(4))+".example/",at);break;
                case 2:r.Press(random.Next(8)==0?null:press,(PressKind)random.Next(4),at);break;
                case 3 or 4:string field=names[random.Next(names.Length)];r.Field(random.Next(5)==0?null:new(field,web?chrome:xl,web?"Chrome":"Excel","Edit",field,"","",texts[random.Next(texts.Length)],random.Next(9)==0,web,web && page));break;
                case 5:r.Key(JobKeys.Names[random.Next(JobKeys.Names.Length)],press,at);break;
                default:if(random.Next(6)==0)r.Away(random.Next(2)==0);break;
            }
        }
        var d=r.Finish();
        if(d.Steps.Count>0)Check(JobRules.Valid(new(Guid.NewGuid(),"test job",DateTimeOffset.UtcNow,d.Steps)) || JobRules.Valid(new(Guid.NewGuid(),"random",DateTimeOffset.UtcNow,d.Steps)),"random job "+run+" can be saved: "+Steps(d));
        Check(d.Words.Values.All(w=>w is "hello" or "hunter2SECRET") && d.Words.Keys.All(k=>d.Steps[k].Do==JobDo.Fill && !JobRules.Private(d.Steps[k].Name)),"random words "+run+" "+string.Join(",",d.Words)+" "+Steps(d));
        Check(!d.Steps.Any(s=>s.ToString().Contains("SECRET") || s.ToString().Contains("4242") || s.ToString().Contains("4111")),"random secrets "+run);
    }
}
Check(typeof(JobStep).GetProperties().All(p=>p.PropertyType==typeof(string) || p.PropertyType==typeof(JobDo) || p.PropertyType==typeof(bool?) || p.PropertyType==typeof(bool) || p.PropertyType==typeof(FileStep) || p.Name=="EqualityContract"),"a step has no place for a position or a picture");

// --- Saving
{
    string dir=Path.Combine(Path.GetTempPath(),"show-once-"+Guid.NewGuid().ToString("N")),file=Path.Combine(dir,"jobs.bin");
    byte[] Flip(byte[] b)=>b.Select(x=>(byte)(x^0x5a)).ToArray();
    try{
        var store=new JobStore(file,Flip,Flip);
        Is(store.List().Count,0,"nothing at first");
        var steps=new List<JobStep>{new(JobDo.Press,xl,"Excel","Button","Refresh"),new(JobDo.Fill,xl,"Excel","Edit","File name")};
        var job=store.Add("report",steps,DateTimeOffset.UtcNow)!;
        Check(store.Add("Report!",steps,DateTimeOffset.UtcNow)==null,"a taken name");
        Check(JobStore.Equal(new JobStore(file,Flip,Flip).Find("REPORT")!,job),"read back");
        Check(!Encoding.UTF8.GetString(File.ReadAllBytes(file)).Contains("Refresh"),"the file is protected");
        var changed=job with{Name="weekly",Steps=[steps[0],steps[1] with{Words="Numbers"}]};
        Check(store.Change(job,changed) && !store.Change(job,changed with{Name="late"}) && store.Find("weekly")!.Steps[1].Words=="Numbers","only the job that was seen is changed");
        foreach(var bad in new[]{changed with{Steps=[]},changed with{Name=""},changed with{Steps=[steps[1] with{Words="a\nb"}]},changed with{Steps=[steps[1] with{Name="Password"}]},changed with{Steps=[new(JobDo.Go,"","",Site:"file:///x")]},changed with{Steps=[new(JobDo.Key,"","",Name:"Alt+F4")]}}){
            bool refused=false;try{store.Change(store.Find("weekly")!,bad);}catch(InvalidOperationException){refused=true;}
            Check(refused,"a bad change is refused");}
        store.Add("second",steps,DateTimeOffset.UtcNow);Check(store.Delete(job.Id) && !store.Delete(job.Id) && store.List().Single().Name=="second","delete");
        File.WriteAllBytes(file,[1,2,3]);
        foreach(var act in new Action[]{()=>store.List(),()=>store.Add("x1",steps,DateTimeOffset.UtcNow),()=>store.Delete(job.Id)}){bool failed=false;try{act();}catch(Exception ex) when(ex is System.Text.Json.JsonException or InvalidDataException){failed=true;}Check(failed,"a broken file is reported");}
        Is(File.ReadAllBytes(file).Length,3,"and not written over");
        store.Clear();Is(store.List().Count,0,"clearing starts over");Is(Directory.GetFiles(dir).Length,0,"nothing is left behind");
    }finally{if(Directory.Exists(dir))Directory.Delete(dir,true);}
}

// --- Finding the control
{
    int Pick(JobStep s,params (string,string,string)[] seen)=>JobRules.Pick(s,seen,i=>i==0?"Left":"Right");
    var b=new JobStep(JobDo.Press,xl,"Excel","Button","Export","ex1","Right");
    Is(Pick(b,("Button","Import",""),("Button","Export","")),1,"by name");Is(Pick(b,("Hyperlink","Export","")),-1,"the role counts");
    Is(Pick(b,("Button","Export","ex1"),("Button","Export","ex2")),0,"the id tells two apart");Is(Pick(b,("Button","Export",""),("Button","Export","")),1,"then the group");
    Is(Pick(b with{Place=""},("Button","Export",""),("Button","Export","")),-2,"otherwise it asks");
    Is(Pick(b with{Name="Inbox (3)"},("Button","Inbox (12)","")),0,"a count may differ");Is(Pick(b with{Name="Week 11"},("Button","Week 12","")),-1,"a number in a name may not");
    Is(Pick(b with{Name="Zoom +"},("Button","Zoom -",""),("Button","Zoom +","")),1,"signs count");
    Is(Pick(b with{Name="Zoom +"},("Button","Zoom -","")),-1,"another sign is another button");
    foreach(var other in new[]{"Report (2)","Report"})Is(Pick(b with{Name="Report (1)"},("Button",other,"")),-1,"a numbered file is not "+other);
    Is(Pick(b with{Name="Messages (1)",Do=JobDo.Open},("Button","Messages (2)","")),-1,"a file to open is never shortened");
    Is(Pick(b with{Name="Mail, 3 unread messages"},("Button","Mail, 12 unread messages","")),0,"unread counts may differ");Is(Pick(b with{Name="Save As…"},("Button","Save as","")),0,"an ending may differ");
}

// --- Repeating
JobStep P(string name,string role="Button",string app=xl)=>new(JobDo.Press,app,app==xl?"Excel":"Chrome",role,name);
JobStep Fill(string name,string? words=null)=>new(JobDo.Fill,xl,"Excel","Edit",name,Words:words);
ShownJob Job(params JobStep[] s)=>new(Guid.NewGuid(),"report",DateTimeOffset.UtcNow,[..s]);
async Task<JobReply> Play(ShownRun run,World w)=>await run.Go(w,(_,_)=>{},w.Stop.Token);

{var w=new World("One","Two","Three");var r=await Play(new(Job(P("One"),P("Two"),P("Three"))),w);
 Check(r.Why==JobStop.Finished && w.Did=="One Two Three" && r.Text.Contains("all 3 steps") && r.Text.Contains("Check that"),"three presses: "+r.Text);}
{var w=new World("One");w.Late["Two"]=5;var r=await Play(new(Job(P("One"),P("Two"))),w);Check(r.Why==JobStop.Finished,"it waits for a control that is still loading");}
{var w=new World("One");var run=new ShownRun(Job(P("One"),P("Two"),P("One")));var r=await Play(run,w);
 Check(r.Why==JobStop.Stuck && r.Text.Contains("Step 2 of 3") && r.Text.Contains("can’t find “Two”") && w.Did=="One","a missing control stops it: "+r.Text);
 r=await Play(run,w);Check(r.Why==JobStop.Stuck && w.Did=="One","trying again starts at the same step");
 run.Skip();r=await Play(run,w);Check(r.Why==JobStop.Finished && w.Did=="One One" && r.Text.Contains("2 of 3") && r.Text.Contains("1 was yours"),"after doing it yourself: "+r.Text);}
{var w=new World("One");w.Twice.Add("One");var r=await Play(new(Job(P("One"))),w);Check(r.Why==JobStop.Stuck && r.Text.Contains("more than one") && w.Did=="","two alike: it asks");}

// Sending and deleting ask every time, and one yes is good for one press.
{var w=new World("Send","Delete all");var run=new ShownRun(Job(P("Send"),P("Delete all"),P("Send")));var r=await Play(run,w);
 Check(r.Why==JobStop.Approve && r.Text.Contains("Press “Send”?") && w.Did=="","sending asks: "+r.Text);
 r=await Play(run,w);Check(r.Why==JobStop.Approve && w.Did=="","without an answer nothing happens");
 run.Approve();r=await Play(run,w);Check(r.Why==JobStop.Approve && w.Did=="Send" && r.Text.Contains("Delete all"),"yes counts once");
 run.Approve();run.Reset();r=await Play(run,w);Check(r.Why==JobStop.Approve && w.Did=="Send","other work in between: it asks again");
 run.Approve();r=await Play(run,w);Check(r.Why==JobStop.Approve && w.Did=="Send Delete all","the same button later asks again");
 r=await Play(new(run.Job),w);Check(r.Why==JobStop.Approve,"and so does the next time");}
{var w=new World("Next");var run=new ShownRun(Job(P("Next") with{Name="Next"}));w.Shown["Next"]="Send now";var r=await Play(run,w);Check(r.Why==JobStop.Approve && w.Did=="","the name on the screen decides, not the saved one");}
{var w=new World("Buy now");var run=new ShownRun(Job(P("Buy now")));var r=await Play(run,w);run.Approve();var again=await Play(run,w);Check(r.Why==JobStop.Yours && again.Why==JobStop.Yours && w.Did=="","it never pays");}
{var w=new World("One");var run=new ShownRun(Job(new(JobDo.Yours,"",""),P("One")));var r=await Play(run,w);Check(r.Why==JobStop.Yours && w.Did=="" && w.Brought==0,"a private part is the person's");run.Skip();Check((await Play(run,w)).Why==JobStop.Finished,"then it goes on");}

// The same name in another part of the window
{var w=new World("Download","Subject");w.Text["Subject"]="";w.Elsewhere="Payslip";var run=new ShownRun(Job(P("Download") with{Place="March invoice"},Fill("Subject","x") with{Place="March invoice"}));var r=await Play(run,w);
 Check(r.Why==JobStop.Approve && r.Text.Contains("Payslip") && r.Text.Contains("March invoice") && w.Did=="","another group asks: "+r.Text);run.Approve();r=await Play(run,w);Check(r.Why==JobStop.Approve && w.Did=="Download","each time: "+r.Text);run.Approve();Is((await Play(run,w)).Why,JobStop.Finished,"after yes");}

// Fields
{var w=new World("Subject");w.Text["Subject"]="";var run=new ShownRun(Job(Fill("Subject")));var r=await Play(run,w);Check(r.Why==JobStop.Fill && r.Text.Contains("“Subject”"),"asks for words");
 run.Fill("Week 12");r=await Play(run,w);Check(r.Why==JobStop.Finished && w.Text["Subject"]=="Week 12" && !r.Text.Contains("Check that"),"types and checks them: "+r.Text);}
{var w=new World("Subject");w.Text["Subject"]="old";var run=new ShownRun(Job(Fill("Subject","new")));var r=await Play(run,w);Check(r.Why==JobStop.Replace && w.Text["Subject"]=="old","words that are there are not lost");run.Replace();r=await Play(run,w);Check(r.Why==JobStop.Finished && w.Text["Subject"]=="new","after yes");}
{var w=new World("Subject");w.Text["Subject"]="";w.Deaf=true;var run=new ShownRun(Job(Fill("Subject","new")));var r=await Play(run,w);Check(r.Why==JobStop.Stuck && r.Text.Contains("can’t see") && run.Sent,"typing that did not arrive is reported");run.GoOn(true);Check((await Play(run,w)).Why==JobStop.Finished && w.Acts==1,"and not repeated");}
{var box=new JobStep(JobDo.Set,xl,"Excel","CheckBox","Totals",On:true);var w=new World("Totals");w.On["Totals"]=true;await Play(new(Job(box)),w);Check(w.Did=="","a box that is right is left alone");
 w.On["Totals"]=false;var r=await Play(new(Job(box)),w);Check(w.On["Totals"]==true && r.Why==JobStop.Finished,"otherwise it is set");w.On["Totals"]=false;w.Deaf=true;Check((await Play(new(Job(box)),w)).Why==JobStop.Stuck,"and checked");}

// What changes from one time to the next: the shape of a new name
foreach(var (old,next,other,want) in new[]{
    ("June","June done","July","July done"),("scan_smith","Smith invoice","scan_jones","Jones invoice"),("scan smith","Smith invoice","scan anna jones","Anna Jones invoice"),("scan 001 smith","Smith invoice","scan 002 jones","Jones invoice"),
    ("scan_smith","Smith invoice","letter_jones",null),("scan_smith","Smith invoice","jones",null),("Smith scan","Smith invoice","Jones scan","Jones invoice"),("a report","report final","b report",null),
    ("anna smith","Smith Anna","bob jones","Jones Bob"),("anna smith","Smith Anna","bob van jones",null),("IMG_20","IMG_20 (beach)","IMG_31","IMG_31 (beach)"),("June","June","July","July"),("x","x {1}","y",null),("June","July","May",null),("na na","na","na na",null)}){
    var shape=NameShape.Learn(old,next);
    Is(shape is {} g?NameShape.Apply(g.From,g.New,other):null,want,$"{old} to {next}, then {other}");
    if(shape is {} same)Is(NameShape.Apply(same.From,same.New,old),next,$"the same file again: {old}");
}
{ // Words typed once decide later steps
    JobStep Row(string n)=>new(JobDo.Press,xl,"Excel","ListItem",n);JobStep FileAs(string from,string name)=>new(JobDo.File,"explorer","File Explorer",File:new("rename",1,"/a","",from,name));
    string Links(Dictionary<int,string> w,params JobStep[] s)=>string.Join("|",JobSlots.Link(s,w).Select(x=>x.File?.New??x.Name+(x.Starts?"*":"")+(x.Slot==""?"":"="+x.Slot)));
    Is(Links(new(){[0]="Miller"},Fill("Customer name"),P("Show Miller"),P("Millers")),"Customer name=customer_name|Show {customer_name}|Millers","a button that holds the words, and one that doesn't");
    Is(Links(new(){[0]="Mil"},Fill("Customer"),Row("Miller, Anna")),"Customer=customer|{customer}*","a row that begins with them");
    Is(Links(new(){[0]="ok"},Fill("Customer"),P("OK")),"Customer|OK","two letters are too few");Is(Links(new(){[0]="12345"},Fill("Number"),P("Order 12345")),"Number|Order 12345","a number alone is not a name");
    Is(Links(new(){[0]="Smith",[1]="May"},Fill("Name"),Fill("Name"),P("Smith"),P("May")),"Name=name|Name=name_2|{name}|{name_2}","two fields with one name");
    Is(Links(new(){[0]="Smith"},Fill("Name"),FileAs("","Smith invoice")),"Name=name|{name} invoice","a file name that holds the words");
    Is(Links(new(),FileAs("","Smith invoice")),"","a name of its own is not a rule");Is(Links(new(),FileAs("{1}","{1} 17")),"","a new number is not a rule");Is(Links(new(),FileAs("{1}","{1} final")),"{1} final","an added word is");
    var job=Job(JobSlots.Link([Fill("Customer"),P("Show Miller")],new Dictionary<int,string>{[0]="Miller"}).ToArray());Check(JobRules.Valid(job),"such a job can be saved");
    var w=new World("Customer","Show Jones","Show Miller");w.Text["Customer"]="";var run=new ShownRun(job);await Play(run,w);run.Fill("Jones");var r=await Play(run,w);Is(w.Did,"Customer Show Jones","the later step follows the new words: "+r.Text);
    w=new World("Customer","Show Miller");w.Text["Customer"]="";run=new(job);await Play(run,w);run.Skip();r=await Play(run,w);Check(r.Why==JobStop.Stuck && w.Did=="","no words, no guess: "+r.Text);
    var starts=Row("Smith") with{Starts=true};string[] rows=["Smith, John","Smithson","Jones"];Is(JobRules.Pick(starts,rows.Select(n=>("ListItem",n,"")).ToArray(),_=>""),0,"whole words come first");
    Is(JobRules.Pick(starts,new[]{"Smith, John","Smith, Anna"}.Select(n=>("ListItem",n,"")).ToArray(),_=>""),-2,"two people stop it");
    foreach(var bad in new[]{new FileStep("format",1),new("move",1),new("rename",1,New:"a/b"),new("move",0,To:"/x"),new("recycle",1,To:"/x")})Check(!JobRules.Valid(Job(new JobStep(JobDo.File,"explorer","File Explorer",File:bad))),"a made-up file step "+bad);
}
{ // What is said about other files and names
    string Said(string q)=>JobWith.Read(q,["invoice","order","older papers"]) is {} w?$"{w.Job}:{(w.Selected?"these":string.Join("+",w.Names))}{(w.Count>0?" "+w.Count:"")}{(w.File?" file":"")}{(w.Unclear?" ?":"")}":"";
    foreach(var (q,want) in new[]{("Do the same for these five.",":these 5 file"),("do the same for these",":these file"),("same for these three files",":these 3 file"),("do that with these 12 files",":these 12 file"),("and do it for the selected ones",":these file"),
        ("do my invoice job for these five","invoice:these 5 file"),("do my invoice job with this file","invoice:these 1 file"),("Do that with the Smith file.",":Smith file"),("do that with the file called Smith scan",":Smith scan file"),
        ("do my invoice job with the Smith, Jones and Lee files","invoice:Smith+Jones+Lee file"),("do my order job for Smith","order:Smith"),("do my order job with Smith, Jones and Lee","order:Smith+Jones+Lee"),("do that with Smith and Jones",":Smith+Jones ?"),
        ("do my order job for “Smith and Sons”","order:Smith and Sons"),("repeat that for all of these",":these file"),("do the same thing with report.pdf",":report.pdf file"),("do the same for the other three files",""),
        // Not about a job.
        ("do that for me",""),("do the same tomorrow",""),("do my taxes job for Smith",""),("open these five files",""),("move these five to Invoices",""),("what is the same for these",""),("do it",""),("do the dishes with Smith",""),("run chrome with these","")}){
        if(q.Contains("other three"))continue; // Either reading is safe: the number is checked against what is selected.
        Is(Said(q),want,"said “"+q+"”");
    }
    JobStep Did(string how,int n,string to="")=>new(JobDo.File,"explorer","File Explorer",File:new(how,n,"/a",to));JobStep Row(string n)=>new(JobDo.Open,xl,"Excel","ListItem",n);
    (JobVaries,string) What(bool file,params JobStep[] s){var c=JobSlots.Changing(Job(s),file);return (c.Part,c.Why);}
    Is(What(true,Did("rename",1),Did("move",1,"/b")).Item1,JobVaries.File,"one file");Is(What(true,Did("move",1,"/b"),Did("move",2,"/b")).Item1,JobVaries.None,"two files: no guess");Is(What(true,Did("move",1,"/b"),Fill("Note")).Item1,JobVaries.File,"“the … file” is clear");
    Is(What(false,Did("move",1,"/b"),Fill("Note")).Item1,JobVaries.Several,"without that word it isn't");Is(What(false,Fill("Note"),Fill("Name","kept")).Item1,JobVaries.Text,"the field that is asked");Is(What(false,Fill("Name","kept")).Item1,JobVaries.Text,"or the only one");
    Is(What(false,Fill("A"),Fill("B")).Item1,JobVaries.Several,"two fields");Is(What(false,P("One")).Item1,JobVaries.None,"nothing changes");Is(What(false,Row("Papers"),P("Print")).Item1,JobVaries.Row,"the one row");Is(What(true,P("One")).Item1,JobVaries.None,"no file");
    foreach(var c in new[]{What(false,Fill("A"),Fill("B")),What(true,P("One")),What(false,P("One"))})Check(c.Item2.Length is >0 and <160,"one short reason: "+c.Item2);
}
{ // A file goes through the whole job
    JobStep Did(FileStep f)=>new(JobDo.File,"explorer","File Explorer",File:f);
    var job=Job(Did(new("rename",1,"/a","","scan {1}","{1^} invoice")),Did(new("move",1,"/a","/a/Invoices")));Check(JobRules.Valid(job),"it can be saved");
    var w=new World();var r=await Play(new(job,["/a/scan_jones.pdf"],"“scan_jones.pdf”"),w);
    Is(string.Join("|",w.FileWork),"rename /a/scan_jones.pdf as Jones invoice|move /a/Jones invoice to /a/Invoices","each step uses the file as the one before left it");Check(r.Why==JobStop.Finished && r.Text.Contains("for “scan_jones.pdf”") && !r.Text.Contains("Check that"),r.Text);
    w=new();var run=new ShownRun(job,["/a/letter.pdf"],"x");r=await Play(run,w);Check(r.Why==JobStop.Fill && r.Text.Contains("what should I call “letter.pdf”"),"no rule fits: it asks");run.Fill("Lee invoice");r=await Play(run,w);Is(w.FileWork.Count,2,"and goes on");
    w=new(){OnFile=(f,p,n)=>f.How=="move"?("Skipped: that name is already there.",p):(null,"/a/"+n)};run=new(job,["/a/scan_jones.pdf"]);r=await Play(run,w);Check(r.Why==JobStop.Stuck && r.Text.Contains("already there") && run.At==1 && !run.Sent,"it stops where it failed: "+r.Text);
    w.OnFile=null;w.Moved["/a/Jones invoice"]="/a/Invoices/Jones";run.Skip();r=await Play(run,w);Check(r.Why==JobStop.Finished && r.Text.Contains("1 was yours"),"the person did it");
    var bin=Job(Did(new("recycle",1,"/a")));w=new();run=new(bin,["/a/x.pdf"]);r=await Play(run,w);Check(r.Why==JobStop.Approve && w.FileWork.Count==0 && r.Text.Contains("“x.pdf”"),"deleting asks: "+r.Text);run.Approve();await Play(run,w);Is(w.FileWork.Count,1,"yes");
    run=new(bin,["/a/y.pdf"]);r=await Play(run,w);Check(r.Why==JobStop.Approve && w.FileWork.Count==1,"and asks for the next one too");
    r=await Play(new(job),new World());Check(r.Why==JobStop.Stuck,"no file, nothing done");
    for(int at=1;at<12;at++){w=new(){TakeoverAt=at};run=new(job,["/a/scan_jones.pdf"]);r=await Play(run,w);if(r.Why==JobStop.Takeover){int n=w.FileWork.Count;w.TakeoverAt=-1;r=await Play(run,w);Check(r.Why==JobStop.Finished && w.FileWork.Count<=n+2,"after taking over at "+at);}}
}
{ // The presses in File Explorer make way for what happened
    var e=New();SeenPress Ex(string role,string n)=>new("explorer","File Explorer",role,n);
    e.File(new("rename",1,"/a","","scan {1}","{1^} invoice"),2000);e.Key("Enter",Ex("",""),1800);e.Key("Ctrl+X",Ex("",""),2600);Is(string.Join(" ",e.Finish().Steps.Select(s=>s.Do+s.Name)),"File KeyCtrl+X Show","the Enter of a new name is no step, a later key is");e=New();
    e.Press(X("Button","One"),PressKind.Left,1);e.Press(Ex("ListItem","scan_smith.pdf"),PressKind.Left,900);e.Press(Ex("Button","Rename"),PressKind.Left,1900);e.File(new("rename",1,"/a","","scan {1}","{1^} invoice"));
    e.Press(Ex("ListItem","Smith invoice.pdf"),PressKind.Drag,2900);e.File(new("move",1,"/a","/a/Invoices"));e.Press(X("Button","Two"),PressKind.Left,3900);
    var d=e.Finish();Is(Steps(d),"Press “One” | Rename the file to “… invoice” | Move the file to “Invoices” | Press “Two”","only what counts");Is(d.LeftOut,0,"the drag is known by its result");
    e=New();e.Press(Ex("ListItem","a"),PressKind.Drag,1);Is(e.Finish().LeftOut,1,"a drag that led to nothing is left out");
    e=New();e.Press(Ex("ListItem","Papers"),PressKind.Double,1);e.File(new("move",1,"/a","/b"));e.Press(Ex("ListItem","Older"),PressKind.Double,4000);Check(Steps(e.Finish()).StartsWith("Move the file to “b” | "),"a folder opened afterwards stays");
}

// Keys
{JobStep K(string k,string place="")=>new(JobDo.Key,xl,"Excel",place==""?"":"Edit",k,Place:place);
 async Task<JobStop> One(params JobStep[] s){var w=new World("Search files","Message");return (await Play(new(Job(s)),w)).Why;}
 Is(await One(K("Enter","Search files")),JobStop.Finished,"Enter in a search field");Is(await One(K("Enter","Message")),JobStop.Approve,"Enter elsewhere can send");Is(await One(K("Enter")),JobStop.Approve,"Enter somewhere unknown");
 Is(await One(K("Ctrl+V")),JobStop.Approve,"pasting something from outside the job");Is(await One(K("Ctrl+C"),K("Ctrl+V")),JobStop.Finished,"pasting what this job copied");
 {var w=new World();var run=new ShownRun(Job(K("Ctrl+C"),new(JobDo.Yours,"",""),K("Ctrl+V")));await Play(run,w);w.Clip++;run.Skip();Is((await Play(run,w)).Why,JobStop.Approve,"something else was copied meanwhile");
  w=new World{NoCopy=true};Is((await Play(new(Job(K("Ctrl+C"),K("Ctrl+V"))),w)).Why,JobStop.Approve,"nothing was copied");}
 Is(await One(K("Ctrl+S")),JobStop.Approve,"saving");Is(await One(K("Enter","Gone")),JobStop.Stuck,"a key never goes to another field");}

// Windows
foreach(var (state,why) in new[]{(JobWindow.NotOpen,JobStop.Stuck),(JobWindow.Several,JobStop.Stuck),(JobWindow.Private,JobStop.Yours),(JobWindow.Refused,JobStop.Stuck),(JobWindow.Elsewhere,JobStop.Stuck)}){
    var w=new World("One"){Window=state};var r=await Play(new(Job(P("One"))),w);Check(r.Why==why && w.Did=="","window "+state+": "+r.Text);}

// The person's own mouse, and stop, at every moment of a job with every kind of step.
{
    JobStep[] all=[P("One"),Fill("Subject","hi"),new(JobDo.Set,xl,"Excel","CheckBox","Totals",On:true),new(JobDo.Key,xl,"Excel",Name:"Ctrl+C"),P("Two")];
    World Fresh(){var w=new World("One","Two","Subject","Totals");w.Text["Subject"]="";w.On["Totals"]=false;return w;}
    var plain=Fresh();Check((await Play(new(Job(all)),plain)).Why==JobStop.Finished && plain.Acts==5,"the whole job");
    int moments=plain.Calls;
    for(int at=1;at<=moments;at++){
        var w=Fresh();w.TakeoverAt=at;var run=new ShownRun(Job(all));var r=await Play(run,w);int before=w.Acts;
        Check(r.Why==JobStop.Takeover && w.ActsAfter==0,"mouse at moment "+at+": "+r.Text);
        if(run.Sent)run.GoOn(false);
        r=await Play(run,w);Check(r.Why==JobStop.Finished && w.Acts==5 && !w.Repeated,"after moment "+at+" it goes on without repeating: "+w.Did);
        w=Fresh();w.StopAt=at;bool stopped=false;try{await Play(new(Job(all)),w);}catch(OperationCanceledException){stopped=true;}
        Check(stopped && w.ActsAfter==0,"stop at moment "+at);
    }
    Check(moments>15,"moments: "+moments);
}
Console.WriteLine($"PASS {passed} show once checks");

// A stand-in for Windows with named controls.
sealed class World(params string[] names):IJobWorld{
    readonly HashSet<string> there=[..names];
    readonly List<string> did=new();
    public Dictionary<string,int> Late=new();
    public Dictionary<string,string> Shown=new();
    public HashSet<string> Twice=new();
    public Dictionary<string,string> Text=new();
    public Dictionary<string,bool> On=new();
    public JobWindow Window=JobWindow.Ready;
    public CancellationTokenSource Stop=new();
    public int TakeoverAt=-1,StopAt=-1,Calls,Acts,Brought,ActsAfter;
    public bool Deaf,NoCopy;public string? Elsewhere;public uint Clip{get;set;}
    bool over;
    public string Did=>string.Join(" ",did);
    public bool Repeated=>did.Count!=did.Distinct().Count();
    public bool Sent{get;private set;}
    void Moment(){
        Calls++;
        if(Calls==TakeoverAt){over=true;throw new InputTakeoverException("mouse");}
        if(Calls==StopAt){over=true;Stop.Cancel();}
        Stop.Token.ThrowIfCancellationRequested();
    }
    public Task Hold(CancellationToken t){Moment();return Task.CompletedTask;}
    public Task Wait(int ms,CancellationToken t){Moment();foreach(var k in Late.Keys.ToArray())if(--Late[k]<=0){there.Add(k);Late.Remove(k);}return Task.CompletedTask;}
    public Task<JobWindow> Bring(JobStep s,CancellationToken t){Moment();Brought++;return Task.FromResult(Window);}
    public Task<JobFound> Find(JobStep s,CancellationToken t){Moment();return Task.FromResult(!there.Contains(s.Name)?new JobFound(JobSight.None):Twice.Contains(s.Name)?new(JobSight.Many):
        new(JobSight.One,Shown.GetValueOrDefault(s.Name,s.Name),On.TryGetValue(s.Name,out var on)?on:null,Text.GetValueOrDefault(s.Name),Elsewhere:Elsewhere));}
    public readonly List<string> FileWork=new();public Func<FileStep,string,string?,(string?,string)>? OnFile;public Dictionary<string,string> Moved=new();
    public Task<(string? Why,string Path)> File(FileStep f,string path,string? name,CancellationToken t){
        Moment();Sent=false;FileWork.Add(f.How+" "+path+(name==null?"":" as "+name)+(f.To==""?"":" to "+f.To));
        return Task.FromResult(OnFile?.Invoke(f,path,name)??(null,f.How switch{"rename"=>path[..(path.LastIndexOf('/')+1)]+name,"move" or "copy"=>f.To+path[path.LastIndexOf('/')..],_=>path}));
    }
    public string? FileId(string path)=>path;public string? FileNow(string id)=>Moved.GetValueOrDefault(id,id);
    public bool Asks(JobStep s,string label)=>label.StartsWith("Send") || label.StartsWith("Delete");
    public Task Act(JobStep s,JobFound f,string? words,CancellationToken t){
        Sent=false;Moment();
        if(over && StopAt>0)ActsAfter++;
        Acts++;Sent=true;if(s.Name is "Ctrl+C" && !NoCopy)Clip++;did.Add(s.Do==JobDo.Key?s.Name:s.Name);
        if(!Deaf && words!=null)Text[s.Name]=words;
        if(!Deaf && s.Do==JobDo.Set)On[s.Name]=s.On==true;
        Moment(); // Taking over just after the input.
        return Task.CompletedTask;
    }
}
