using DrewOrbit;

// Which words start, change or mend a taught job, and which are about something else.
int passed=0,failed=0;
void Check(bool ok,string name){if(ok)passed++;else{failed++;Console.WriteLine("FAIL "+name);}}
void Is<T>(T got,T want,string name)=>Check(EqualityComparer<T>.Default.Equals(got,want),$"{name}: got “{got}”, not “{want}”");
ShownStep P(string n,string role="Button")=>new(JobDo.Press,"excel","Excel",role,n);
ShownStep F(string n,string? w=null,string slot="")=>new(JobDo.Fill,"excel","Excel","Edit",n,Words:w,Slot:slot);
ShownJob Job(string name,params ShownStep[] s)=>new(Guid.NewGuid(),name,default,s.ToList());

{ // --- Other words for the same job
    ShownJob[] all=[Job("weekly number report",P("A")),Job("invoices",P("A")),Job("music export",P("A")),Job("week 11",P("A")),Job("Miller backup",P("A")) with{Also=["the nightly thing","safety copy"]},Job("clean up downloads",P("A"))];
    foreach(var (said,want,sure) in new[]{
        ("do my number report weekly job","weekly number report",true),("Can you do the weekly numbers reports?","weekly number report",true),("do my invoice job","invoices",true),("handle my invoices","invoices",false),("please take care of the invoices","invoices",false),
        ("run my invoicing job","invoices",false),("do my weekly report job","weekly number report",false),("can you handle the weekly numbers","weekly number report",false),("do the job for the weekly numbers","weekly number report",false),("time for my weekly report job","weekly number report",false),
        ("get my invoices done","invoices",true),("I need my invoices done","invoices",true),("I want to do my invoices now","invoices",true),("my invoice job please","invoices",true),("the weekly report job","weekly number report",false),
        ("do my week 11 job","week 11",true),("do my backup job","Miller backup",false),("do my safety copy job","Miller backup",true),("do the safety copy","Miller backup",true),("do my downloads clean up job","clean up downloads",true),("cleaning up downloads job","clean up downloads",true),
        ("start the job called music export","music export",true),("do the music export thing","music export",true),("do my invoces job","invoices",false)}){
        var g=JobCall.Read(said,all);Is(g?.Job?.Name,want,"“"+said+"”");if(g?.Job!=null)Is(g.Sure,sure,"sure about “"+said+"”");
    }
    foreach(string said in new[]{"do my week 12 job","do my music import job","start the music","run the music","play the music","do the report on climate change","make a report","write the weekly report","do it","do that again","do the dishes","start a timer","run chrome","start the download","open my downloads",
        "do you know my invoices","how do I do my invoices","don't do my invoices","do my invoices if it rains","do not run my invoices job","do my taxes","get my coat","I need a break","I need help","what is a week","do my homework job","find me a job","time for lunch","start the week","do a search for weekly news","repeat the last song","do my invoices instead","need for speed","handle this","do my invoice job for these","search for invoicing job","call it my weekly report job","do the same","time for music"})
        Is(JobCall.Read(said,all)?.Job?.Name??(JobCall.Read(said,all)!=null?"several":null),null,"not a job: “"+said+"”");
    var two=JobCall.Read("do my report job",[Job("sales report",P("A")),Job("stock report",P("A"))]);Check(two is {Job:null,Several.Count:2},"two fit: it asks which");
    var inv=all[1];var learned=JobCall.Learn(inv,"the bills","invoices music".Split(' '))!;Is(learned.Also![0],"bills","a yes is kept");Check(JobRules.Valid(learned),"and can be saved");
    Check(JobCall.Read("do my bills job",[learned]) is {Sure:true,Job:{}},"the next time it is sure");Check(JobCall.Learn(learned,"bills",[])==null,"not twice");Check(JobCall.Learn(inv,"music",["music"])==null,"never the name of another job");
    var many=inv;for(int i=0;i<12;i++)many=JobCall.Learn(many,"name "+(char)('a'+i),[])!;Check(many.Also!.Count==JobCall.MaxAlso && JobRules.Valid(many),"eight at most");
}
{ // --- Words that ask to hear or read something. Without the word "job" they are a question.
    var mine=new[]{Job("email",P("A")),Job("report",P("A")),Job("invoice",P("A"))};var names=mine.Select(j=>j.Name).ToArray();
    foreach(string v in new[]{"repeat the","repeat that","repeat this","could you repeat the","handle my","go through my","go through this","take care of the","perform the","do this","do that"})foreach(var j in mine){
        string q=v+" "+j.Name;Check(JobPhrases.Read(q,names).Ask==JobAsk.None,"not at once: “"+q+"”");Check(JobCall.Read(q,mine) is null or {Sure:false},"at most a question: “"+q+"”");
        if(!v.StartsWith("do "))Check(JobCall.Read(q,mine) is {Sure:false,Job:{} asked} && asked==j,"it asks: “"+q+"”");
    }
    foreach(string q in new[]{"repeat my email job","go through my email job","handle the invoice job"})Check(JobPhrases.Read(q,names).Ask==JobAsk.Run || JobCall.Read(q,mine) is {Sure:true},"with the word: “"+q+"”");
    Check(JobPhrases.Read("do my report",names).Ask==JobAsk.Run,"do my report");
}
{ // --- One number, one field
    var now=new DateTime(2026,12,31);var two=Job("order",F("Quantity","2"),F("Copies","2"),F("Customer","Ann"));
    foreach(string v in new[]{"5","5 instead of 2"}){var f=JobValue.Fit(two,v,now);Check(f.Job==null && f.Why.Contains("“Quantity” and “Copies”") && f.Why.Contains("“the same with 5 in Quantity”"),"“"+v+"” asks which: "+f.Why);}
    var one=JobValue.Fit(two,"5 in Quantity",now);Check(one.Job is {} made && made.Steps[0].Words=="5" && made.Steps[1].Words=="2","only there");
    foreach(string number in new[]{"4111 1111 1111 1111","4111111111111111","123-45-6789","123 45 6789","DE89 3704 0044 0532 0130 00","de89370400440532013000","5500-0000-0000-0004","1234 5678 9012 3456"})foreach(string v in new[]{number+" in customer","customer "+number,number+" instead of Ann"})
        Check(JobValue.Fit(two,v,now) is {Job:null,Why:"I don’t put that in a job."},"never: “"+v+"”: "+JobValue.Fit(two,v,now));
    foreach(string fine in new[]{"12/31/2026","2026-12-31","1,250.00","555-0142","Smith 42","31.12.2026 10:30"})Check(JobValue.Fit(two,fine+" in customer",now).Job!=null,"fine: "+fine);
    // A month can be a person.
    var call=JobValue.Fit(Job("calls",F("Note","call May on Thursday")),"June",now);Check(call.Ask.Contains("“call May on Thursday”") && call.Ask.Contains("“call June on Thursday”"),"it asks first: "+call.Ask+call.Why);
    Check(JobValue.Fit(Job("calls",F("Month","May")),"June",now) is {Ask:"",Job:{}},"a month alone doesn’t ask");
}
{ // --- "But" and "this time"
    foreach(var (said,want) in new[]{("The same, but for Friday","Friday"),("do the same but for Friday","Friday"),("same thing, but with Friday this time","Friday"),("do that again, but for Friday.","Friday"),("again, but with Friday","Friday"),("do the same for Friday","Friday"),
        ("do my order job, but for Friday","Friday"),("my order job, but for Friday","Friday"),("do my order job with Friday instead of Thursday","Friday instead of Thursday"),("the same, but change Thursday to Friday","Friday instead of Thursday"),("the same but make it Friday","Friday"),("okay, the same again, but only for Friday","Friday"),("do it for Friday, just this once","Friday"),("same again but use Friday","Friday")})
        Is(JobWith.Read(JobValue.Plain(said),["order"])?.Names.FirstOrDefault(),want,"“"+said+"”");
    foreach(string said in new[]{"I like it, but for Friday I have plans","everything but the first one","open Chrome but not Edge","what's the same but for less","it's good but use another font"})Check(JobWith.Read(JobValue.Plain(said),["order"])==null,"something else: “"+said+"”");
}
{ // --- Where a value goes
    var now=new DateTime(2026,12,31); // A Thursday.
    string? Say(ShownJob j,string v)=>JobValue.Fit(j,v,now) is {Job:{} n}?string.Join("|",n.Steps.Select(s=>s.Do==JobDo.Fill?s.Name+"="+s.Words:s.Name)):null;
    var day=Job("order",F("Customer"),F("Day","Thursday"),P("Thursday list","TabItem"),P("Save"));
    Is(Say(day,"Friday"),"Customer=|Day=Friday|Friday list|Save","a day where the day was, everywhere");Is(Say(day,"tomorrow"),"Customer=|Day=Friday|Friday list|Save","tomorrow is a day");Is(Say(day,"fri"),"Customer=|Day=Friday|Friday list|Save","short");
    Is(Say(day,"customer Smith"),"Customer=Smith|Day=Thursday|Thursday list|Save","a field by its name");Is(Say(day,"Smith as the customer"),"Customer=Smith|Day=Thursday|Thursday list|Save","the other way round");Is(Say(day,"Monday instead of Thursday"),"Customer=|Day=Monday|Monday list|Save","instead of");
    var no=JobValue.Fit(day,"Monday instead of Tuesday",now);Check(no.Job==null && no.Why.Contains("“Tuesday” isn’t in “order”"),"what isn’t there: "+no.Why);
    Is(Say(Job("tabs",P("THU","TabItem")),"Friday"),"FRI","capitals and short names stay");Is(Say(Job("tabs",P("Thu","TabItem")),"Friday instead of Thursday"),"Fri","“Thu” is Thursday");Is(Say(Job("tabs",P("thursday","TabItem")),"Friday"),"friday","small letters stay");
    Is(Say(Job("job m",F("Period","March 2026")),"April"),"Period=April 2026","the year stays");Is(Say(Job("job m",F("Period","March 2026")),"April 2027"),"Period=April 2027","or changes");Is(Say(Job("job m",F("Period","Mar")),"April"),"Period=Apr","short month");
    Is(Say(Job("job w",P("Week 11","ListItem"),F("Title","Plan week 11")),"week 12"),"week 12|Title=Plan week 12","a week");Is(Say(Job("job n",F("Amount","40"),P("Room 12")),"55"),"Amount=55|Room 12","a number, never the one in a name");Is(Say(Job("job t",F("Start","9:30 am")),"10:15 am"),"Start=10:15 am","a time");
    Is(Say(Job("job d",F("Due date"),F("Customer")),"Friday"),"Due date=Friday|Customer=","the field that is for it");
    var both=JobValue.Fit(Job("two",F("From","Monday"),F("To","Friday")),"Tuesday",now);Check(both.Job==null && both.Why.Contains("“Monday” and “Friday”") && both.Why.Contains("Which one"),"two days: it asks: "+both.Why);
    var odd=JobValue.Fit(Job("one",F("Customer")),"Friday",now);Check(odd.Ask.Contains("Should I put “Friday” in “Customer”?") && odd.Job!=null,"a day in a field for people is a question: "+odd.Ask);
    var plain=JobValue.Fit(Job("one",F("Customer")),"Smith",now);Check(plain is {Job:null,Why:""},"a name goes the way it did");Check(JobValue.Fit(Job("one",P("Refresh")),"Friday",now) is {Job:null,Why:""},"nothing to change");
    Is(JobValue.Fit(Job("job x",P("Thursday")),"Password instead of Thursday",now).Why,"I don’t put that in a job.","never a password button");Is(JobValue.Fit(Job("job x",P("Thursday")),"Pay now instead of Thursday",now).Why,"I don’t put that in a job.","never paying");
    var slot=Job("job s",F("Customer","Miller","customer"),P("Show {customer}"));Is(Say(slot,"Smith instead of Miller"),"Customer=Smith|Show {customer}","what follows from it follows");
    Is(Say(Job("may",F("Note","You may sit"),F("Month","May")),"June"),"Note=You may sit|Month=June","“may” is only sometimes a month");
}
{ // --- One step
    foreach(var (said,want) in new[]{
        ("step 3 should press Export","Press 3 Export "),("Step three should press the Export button instead.","Press 3 Export "),("change step 3 to press “Export all”","Press 3 Export all "),("in my order job, step 2 should click Save as","Press 2 Save as order"),("change step 2 of my order job to press Export","Press 2 Export order"),
        ("the last step should press Close","Press -1 Close "),("the second step should type Smith","Type 2 Smith "),("step 2 should always ask me","AskMe 2  "),("ask me every time in step 2","AskMe 2  "),("step 4 should be off","Turn 4 off "),("step 4 should turn it on","Turn 4 on "),
        ("remove step 2","Remove 2  "),("please delete the last step of my order job","Remove -1  order"),("drop step two from the order job","Remove 2  order"),("let me show you step 3 again","Show 3  "),("watch me do step 3","Show 3  "),("I'll show you step 3 of my order job","Show 3  order"),("I’ll do step 5 myself","Mine 5  "),("let me do the last step","Mine -1  ")}){
        var f=JobFixes.Read(said,false);Is(f==null?null:$"{f.How} {f.Step} {f.Text} {f.Job}",want,"“"+said+"”");
    }
    foreach(string said in new[]{"it's called Export now","the button is called Export now","that button has been renamed to Export","press Export instead"}){Check(JobFixes.Read(said,true) is {How:JobMend.Press,Step:0,Text:"Export"},"while it waits: “"+said+"”");Check(JobFixes.Read(said,false)==null,"otherwise not: “"+said+"”");}
    foreach(string said in new[]{"what is step 3?","go to step 3","explain step 3 to me","step by step","the next step is to press the button","my dog is called Max","remove the last paragraph","delete the last email","step 3","read the first step","is step 2 done","skip this step"})Check(JobFixes.Read(said,true)==null,"something else: “"+said+"” "+JobFixes.Read(said,true));
    var job=Job("order",F("Customer",null,"customer"),P("Save"),new(JobDo.Set,"excel","Excel","CheckBox","Packed",On:true),P("Show {customer}"));
    string Mend(int at,JobMend how,string text="",int step=1){var (s,why)=JobFixes.Mend(job,at,new(how,step,text));return s==null?"no: "+why:JobRules.Say(s);}
    Is(Mend(1,JobMend.Press,"Export"),"Press “Export”","another button");Is(Mend(2,JobMend.Turn,"off"),"Turn off “Packed”","off");Is(Mend(0,JobMend.Type,"Smith"),"Type “Smith” in “Customer”","words");
    Check(Mend(1,JobMend.Press,"Buy now").StartsWith("no: I never pay"),"never pays");Check(Mend(1,JobMend.Press,"Show password").StartsWith("no: I leave that to you"),"never a password");Check(Mend(0,JobMend.Type,"4111 1111 1111 1111").StartsWith("no: That looks like"),"never a card number");
    Check(Mend(1,JobMend.Type,"Smith").Contains("let me show you step 2"),"a button doesn’t type");Check(Mend(0,JobMend.Mine).Contains("Step 4 needs the words of step 1"),"another step needs it");Is(Mend(1,JobMend.Mine),"You: press “Save”","the person does it");Check(Mend(1,JobMend.Press,"save").Contains("already"),"nothing new");
    var (next,count,no)=JobFixes.Swap(job,1,[new(JobDo.Go,"chrome","Chrome",Site:"https://x.example/"),P("File","MenuItem"),P("Export"),new(JobDo.Show,"excel","Excel")]);Check(next!=null && count==2 && string.Join("|",next.Steps.Select(s=>s.Name))=="Customer|File|Export|Packed|Show {customer}","two steps for one, without how it was shown: "+no);
    (next,count,no)=JobFixes.Swap(job,0,[F("Client")]);Check(next!=null && next.Steps[0] is {Name:"Client",Slot:"customer"},"a new field keeps what follows from it: "+no);
    (next,_,no)=JobFixes.Swap(job,0,[P("Save")]);Check(next==null && no.Contains("Step 4 needs"),"or stays");
    (next,_,no)=JobFixes.Swap(job,1,[F("Other",null,"customer"),P("Open {customer}")]);Check(next!=null && next.Steps[1].Slot=="customer_2" && next.Steps[2].Name=="Open {customer_2}","two fields never share a name: "+no);
    (next,_,no)=JobFixes.Swap(job,1,[]);Check(next==null && no.Contains("stays as it was"),"nothing seen");
}
Console.WriteLine($"{(failed==0?"PASS":"FAIL")} {passed} job ease checks, {failed} failed");
return failed==0?0:1;
