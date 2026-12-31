using System.Reflection;
using System.Runtime.Loader;
using System.Text;
using DrewOrbit;

// Usage: job-proof <built app folder>
// What must hold before taught jobs can be on without being asked for, as far as it can be shown without Windows.
int passed=0;
void Check(bool ok,string name){if(!ok)throw new Exception("FAIL "+name);passed++;}
const string xl="excel",chrome="chrome";
ShownStep P(string n)=>new(JobDo.Press,xl,"Excel","Button",n);ShownStep F(string n,string? w=null)=>new(JobDo.Fill,xl,"Excel","Edit",n,Words:w);
ShownJob J(string n,params ShownStep[] s)=>new(Guid.NewGuid(),n,DateTimeOffset.UtcNow,[..s]);

// 1. An ordinary request is never taken for a job, whatever the jobs are called.
{
    string[] names=["report","weekly report","backup","invoice","order","notes","music","email","timer","streaming","calendar","screenshot","playlist","photos","shopping","news","weather","homework","payroll","inventory","lights","meeting notes","time sheet","blog post","render","discord","youtube","download","settings","brightness","gaming","morning mail"];
    string[] things=["chrome","spotify","the calendar","my email","the news","youtube","discord","settings","the downloads folder","my notes","the weather","a new tab","the last screenshot"];
    var said=new List<string>{"what is on my calendar today","how do I make a report","what does this invoice say","turn the brightness down","play some music","next song","set a timer for ten minutes","start a timer","start a timer for five minutes","remind me about the report at five","is my download finished","summarize this email","what is the weather","read me the news",
        "make a list for shopping","write an email to Anna about the invoice","what is a time sheet","who ordered this","take a screenshot","make a backup of this folder","translate this blog post","why is discord so loud","close the timer","the report is wrong","I sent the invoice yesterday","my homework is done","what jobs are open near me","find me a job in Boston",
        "how do I do a backup","did I do my homework","should I do the payroll today","do you know the weather","what should I do","do nothing","click export","press the save button","scroll down","type hello world","go to step 3 on this page","read step 2 again","what is step 4","explain the last step","show me how to do this","help me with this report"};
    foreach(string t in things)foreach(string v in new[]{"open ","close ","show me ","search for ","switch to ","go to ","minimize ","what is in ","where is ","move "})said.Add(v+t);
    foreach(var known in names.Select(n=>new[]{n}).Append(names)){
        var all=known.Select(n=>J(n,F("Customer"),P("Thursday"),P("Save"))).ToArray();
        foreach(string q in said){
            var ask=JobPhrases.Maybe(q)?JobPhrases.Read(q,known).Ask:JobAsk.None;
            Check(ask is JobAsk.None or JobAsk.Unknown,"“"+q+"” with “"+known[0]+"” is "+ask);
            Check(!(JobCall.Maybe(q) && JobCall.Read(q,all) is {}),"“"+q+"” is taken for “"+known[0]+"”");
            Check(!(JobFixes.Maybe(q) && JobFixes.Read(q,false) is {}),"“"+q+"” changes a step");
        }
    }
}
// 2. Labels of real buttons that send, buy, delete, publish or end something. Each one asks, or is never pressed.
{
    string folder=Path.GetFullPath(args[0]);
    AssemblyLoadContext.Default.Resolving+=(c,n)=>{string f=Path.Combine(folder,n.Name+".dll");return File.Exists(f)?c.LoadFromAssemblyPath(f):null;};
    var asks=Assembly.LoadFrom(Path.Combine(folder,"Godview.dll")).GetType("DrewOrbit.Desktop",true)!.GetMethod("JobAsks",BindingFlags.Static|BindingFlags.NonPublic)!;
    bool Asks(string role,string l)=>(bool)asks.Invoke(null,[role,l])! || JobRules.Lasts(role,l) || JobRules.Pays(l);
    // These open something first, or only go to a page. What comes after them asks.
    var opens=new HashSet<string>{"Add member","Add people","Forward","Import","Import contacts","Import data","Move","Move file","Quote","Rate","Rename","Report"};
    var labels=File.ReadLines(Path.Combine(AppContext.BaseDirectory,"lasting.txt")).Where(l=>l.Length>0).ToArray();
    foreach(string l in labels)foreach(string role in new[]{"Button","MenuItem","Hyperlink"})if(!opens.Contains(l) && (l,role)!=("Format","MenuItem"))Check(Asks(role,l),role+" “"+l+"” is pressed without a question");
    Check(labels.Length>300,"enough labels");
    foreach(string l in new[]{"Export","Refresh","Next","Preview","Filter","Sort by name","Show details","New tab","Back","Zoom in","Bold","Select all","Thursday","Settings","Release notes","Push notifications","Load more","Dashboard","Reports","Assignments","Claims","Commits","Trades","Likes"})Check(!Asks("Button",l),"“"+l+"” would ask every time");
}
// 3. What is shown on private pages and in private fields is nowhere in the saved file.
{
    string[] secrets=["hunter2Blue9","4111 1111 1111 1111","tulip-42-rain","anna@mail.example","482913","DE89370400440532013000"];
    string[] fields=["Password","Current password","New password","PIN","One-time code","Verification code","Security code","CVV","Card number","Expiry date","IBAN","Account number","Social security number","Recovery code","API key","Secret question"];
    var file=Path.Combine(Path.GetTempPath(),"job-proof-"+Guid.NewGuid().ToString("N")+".bin");byte[]? raw=null;
    var store=new JobStore(file,d=>raw=d.ToArray(),d=>d.ToArray());int kept=0;
    try{
        foreach(string field in fields)foreach(string secret in secrets)foreach(bool marked in new[]{true,false}){
            var r=new JobRecorder();r.Front(chrome,"Chrome",JobPlace.Open);r.Page(chrome,"https://shop.example/",0);
            r.Press(new(chrome,"Chrome","Button","Refresh",Browser:true,Page:true,Site:"https://shop.example"),PressKind.Left,1000);
            // The app gives no text at all for a field that is marked as a password. Here even that is let through.
            SeenField Typing(string t)=>new("k",chrome,"Chrome","Edit",field,"","",t,marked,true,true,"https://shop.example");
            r.Field(Typing(""));r.Field(Typing(secret[..2]));r.Field(Typing(secret));r.Field(null);
            r.Press(new(chrome,"Chrome","Button",secret.Any(char.IsLower) && !secret.Contains('@') || secret=="482913"?"Show code":"Show "+secret,Browser:true,Page:true,Site:"https://shop.example"),PressKind.Left,5000);
            r.Front("",  "",JobPlace.Private);r.Press(new(chrome,"Chrome","Button",secret,Browser:true,Page:true),PressKind.Left,9000);r.Field(Typing(secret));r.Front(chrome,"Chrome",JobPlace.Open);
            r.Press(new(chrome,"Chrome","Button","Close panel",Browser:true,Page:true,Site:"https://shop.example"),PressKind.Left,20000);
            var d=r.Finish();Check(!d.Words.Values.Any(w=>w.Contains(secret)),field+": offered to keep “"+secret+"”");
            var job=store.Add("job "+(kept%26 is var n?(char)('a'+n)+"x"+(char)('a'+kept/26):""),d.Steps,DateTimeOffset.UtcNow);Check(job!=null,"saved");
            string text=Encoding.UTF8.GetString(raw!);Check(!text.Contains(secret) && !text.Contains(System.Text.Json.JsonSerializer.Serialize(secret).Trim('"')),field+": “"+secret+"” is in the file "+text);
            store.Delete(job!.Id);kept++;
        }
    }finally{File.Delete(file);}
}
// 4. The person takes over, or says stop, at every single moment of a job. Nothing is pressed after it.
{
    ShownStep[] steps=[P("One"),F("Name","Ann"),P("Send"),new(JobDo.Set,xl,"Excel","CheckBox","Bold",On:true),new(JobDo.Key,xl,"Excel","Edit","Ctrl+A",Place:"Name"),P("Two")];
    foreach(bool stop in new[]{false,true})for(int at=1;;at++){
        var w=new Hands{At=at,Stop=stop};var run=new ShownRun(J("report",steps));JobReply? r=null;
        try{do{r=await run.Go(w,(_,_)=>{},w.Token.Token);if(r.Why==JobStop.Approve)run.Approve();}while(r.Why==JobStop.Approve);}
        catch(OperationCanceledException) when(stop){}
        Check(w.After==0,(stop?"stop":"taking over")+" at moment "+at+": "+w.After+" more");
        if(w.Calls<at){Check(at>40,"many moments: "+at);break;}
        if(stop)continue;
        Check(r!.Why==JobStop.Takeover,"it says so at moment "+at+": "+r.Text);
        // "Continue", also when it happens again and again, never sends twice.
        w.At=-1;run.Resume();
        for(int i=0;i<20 && r.Why!=JobStop.Finished;i++){r=await run.Go(w,(_,_)=>{},default);if(r.Why==JobStop.Approve)run.Approve();else if(r.Why==JobStop.Replace)run.Replace();else if(r.Why==JobStop.Stuck)run.GoOn(true);else if(r.Why==JobStop.Back)run.Stay();}
        Check(r.Why==JobStop.Finished && w.Did.Count(d=>d=="Send")==1 && w.Did.Contains("Two"),"to the end, sent once, from moment "+at+": "+string.Join(" ",w.Did)+" "+r.Text);
    }
}
// 5. A file of a newer version with more in it still opens, and one that is broken is never written over.
{
    var file=Path.Combine(Path.GetTempPath(),"job-proof-"+Guid.NewGuid().ToString("N")+".bin");
    try{
        var store=new JobStore(file,d=>d.ToArray(),d=>d.ToArray());store.Add("report",[P("One")],DateTimeOffset.UtcNow);
        string text=File.ReadAllText(file);File.WriteAllText(file,text.Replace("\"Name\":\"report\"","\"Name\":\"report\",\"Later\":{\"a\":[1,2]}"));Check(store.Find("report")?.Steps.Count==1,"more in it");
        foreach(string bad in new[]{text[..^9],text.Replace("\"Version\":1","\"Version\":2"),"","{}"}){
            File.WriteAllText(file,bad);bool refused=false;try{store.Add("other",[P("One")],DateTimeOffset.UtcNow);}catch(Exception e) when(e is InvalidDataException or System.Text.Json.JsonException){refused=true;}
            Check(refused && File.ReadAllText(file)==bad,"not written over: "+bad[..Math.Min(20,bad.Length)]);
        }
    }finally{File.Delete(file);}
}
Console.WriteLine($"PASS {passed} job proof checks");

sealed class Hands:IJobWorld{
    public int At=-1,Calls,After;public bool Stop;bool over;public CancellationTokenSource Token=new();public readonly List<string> Did=[];
    readonly Dictionary<string,string> text=new();bool bold;public bool Sent{get;private set;}
    void Moment(CancellationToken t){Calls++;if(Calls==At){over=true;if(!Stop)throw new InputTakeoverException("mouse");Token.Cancel();}t.ThrowIfCancellationRequested();}
    public Task Hold(CancellationToken t){Moment(t);return Task.CompletedTask;}public Task Wait(int ms,CancellationToken t){Moment(t);return Task.CompletedTask;}
    public Task<JobWindow> Bring(ShownStep s,CancellationToken t){Moment(t);return Task.FromResult(JobWindow.Ready);}
    public Task<JobFound> Find(ShownStep s,CancellationToken t){Moment(t);return Task.FromResult(new JobFound(JobSight.One,s.Name,s.Do==JobDo.Set?bold:null,s.Do==JobDo.Fill?text.GetValueOrDefault(s.Name,""):null));}
    public bool Asks(ShownStep s,string l)=>l=="Send";public uint Clip=>0;public string? FileId(string p)=>null;public string? FileNow(string i)=>null;
    public Task<(string? Why,string Path)> File(FileStep f,string p,string? n,CancellationToken t)=>throw new NotSupportedException();
    public Task Act(ShownStep s,JobFound f,string? words,CancellationToken t){
        Sent=false;Moment(t);if(over && At>0)After++;Did.Add(s.Name);Sent=true;if(words!=null)text[s.Name]=words;if(s.Do==JobDo.Set)bold=true;Moment(t);return Task.CompletedTask;
    }
}
