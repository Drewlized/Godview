using System.Globalization;
using DrewOrbit;

CultureInfo.CurrentCulture=CultureInfo.GetCultureInfo("en-GB");
int passed=0,failed=0;
void Check(bool ok,string name){if(ok)passed++;else{failed++;Console.WriteLine("FAIL "+name);}}
var zone=TimeZoneInfo.CreateCustomTimeZone("test",TimeSpan.FromHours(-5),"test","test");
// Wednesday, half past four in the afternoon.
DateTimeOffset At(string t)=>new(DateTime.Parse(t,CultureInfo.InvariantCulture),TimeSpan.FromHours(-5));
var now=At("2026-12-30 16:30");
string Show(DateTimeOffset t)=>TimeZoneInfo.ConvertTime(t,zone).ToString("dd HH:mm",CultureInfo.InvariantCulture);
string Read(string text,DateTimeOffset? when=null)=>TaskRecall.Read(text,when??now,zone) is {} a?
    (a.Thing!=""?a.Thing+" | ":"")+(a.Newest?"newest":a.When==""?"":Show(a.From)+" to "+Show(a.To)):"no";

foreach(var (text,expected) in new[]{
    ("What did you do this morning?","30 04:00 to 30 12:00"),
    ("what have you done today","30 00:00 to 30 16:30"),
    ("What did I ask you to do yesterday?","29 00:00 to 30 00:00"),
    ("what did I ask yesterday afternoon","29 12:00 to 29 18:00"),
    ("What did you do for me on Monday?","28 00:00 to 29 00:00"),
    ("what did you do last Wednesday","23 00:00 to 24 00:00"),
    ("what did you do last night","29 18:00 to 30 04:00"),
    ("Tell me what you did this morning","30 04:00 to 30 12:00"),
    ("can you show me what I asked you yesterday","29 00:00 to 30 00:00"),
    ("What did I ask you at 3?","30 14:30 to 30 15:30"),
    ("What did I ask you around 3 p.m.?","30 14:30 to 30 15:30"),
    ("what did I ask you at 9:15","30 08:45 to 30 09:45"),
    ("what did you do at half past two","30 14:00 to 30 15:00"),
    ("what did you do at five","30 04:30 to 30 05:30"),
    ("what did you do yesterday at 5","29 16:30 to 29 17:30"),
    ("what did you do at 10 am on Monday","28 09:30 to 28 10:30"),
    ("what did you do between 2 and 4","30 14:00 to 30 16:00"),
    ("what did you do between 9 and 11 am yesterday","29 09:00 to 29 11:00"),
    ("what did you do from 11 to 1 yesterday","29 11:00 to 29 13:00"),
    ("what have you done since noon","30 12:00 to 30 16:30"),
    ("what have you done since yesterday","29 00:00 to 30 16:30"),
    ("what did you do before noon","30 00:00 to 30 12:00"),
    ("what did you do after 2 pm","30 14:00 to 30 16:30"),
    ("what did you do in the last hour","30 15:30 to 30 16:30"),
    ("what did you do in the past 20 minutes","30 16:10 to 30 16:30"),
    ("what did you do half an hour ago","30 15:52 to 30 16:07"),
    ("what did you do 2 hours ago","30 14:00 to 30 15:00"),
    ("what did you do two days ago","28 00:00 to 29 00:00"),
    ("what did you do this week","23 16:30 to 30 16:30"),
    ("What was the last thing you did?","newest"),("what's my last request","newest"),("what did you just do","no"),("what did you do?","no"),("what did you do just now","30 16:20 to 30 16:30"),
    ("When did you last open Spotify?","open spotify | "),("when did I open the settings app","open settings app | "),
    ("when did I last ask you to close Chrome","close chrome | "),
    ("Did you open Spotify this morning?","open spotify | 30 04:00 to 30 12:00"),
    ("did I ask you to close Chrome yesterday","close chrome | 29 00:00 to 30 00:00"),
    // Not about GODVIEW's own past, or already something else.
    ("what did I do yesterday","no"),("what did you say","no"),("what did you do with my file","no"),("what did you do wrong","no"),
    ("what did she do this morning","no"),("when did Rome fall","no"),("when did the store open","no"),("when did you open it","no"),("did you open it","no"),
    ("did you open Spotify","no"),("what happened yesterday","no"),("what will you do today","no"),("open Spotify","no"),("what did you do at the bank","no"),
    ("show my task history","no"),("don't tell me what you did this morning","no"),("what did you do this morning and close Chrome","no"),
    ("search for what did you do this morning","no"),("what do you do","no"),("what can you do today","no"),("what did you do at 27","no")})
    Check(Read(text)==expected,$"{text}: {Read(text)} instead of {expected}");

// After midnight.
var late=At("2026-12-31 01:15");
foreach(var (text,expected) in new[]{("what did you do today","30 00:00 to 31 01:15"),("what did you do tonight","30 18:00 to 31 01:15"),("what did you do yesterday","29 00:00 to 30 00:00"),
    ("what did you do at 11 pm","30 22:30 to 30 23:30")})
    Check(Read(text,late)==expected,$"late, {text}: {Read(text,late)} instead of {expected}");
Check(Read("what did I ask at 3",At("2026-12-30 09:00")) is "29 14:30 to 29 15:30","three o'clock asked at nine in the morning: "+Read("what did I ask at 3",At("2026-12-30 09:00")));

// Every hour, on days when the clocks change too.
foreach(string id in new[]{"America/New_York","Europe/Berlin","Asia/Tokyo"}){
    var place=TimeZoneInfo.FindSystemTimeZoneById(id);
    foreach(var start in new[]{"2026-03-07","2026-03-28","2026-10-24","2026-10-31","2026-12-30"})
        for(int h=0;h<72;h++){
            var t=new DateTimeOffset(DateTime.Parse(start,CultureInfo.InvariantCulture),TimeSpan.Zero).AddHours(h);
            foreach(string text in new[]{"today","yesterday","at 3","at 2 am","last night","this morning","since noon","2 hours ago","between 1 and 3","on sunday","yesterday at midnight"}){
                try{
                    if(TaskRecall.Read("what did you do "+text,t,place) is not {} a){Check(false,$"{id} {t} {text} not read");continue;}
                    // Something still to come today is allowed, and gets its own answer.
                    Check(a.From<=a.To || a.From>=t,$"{id} {t:o} {text}: {a.From:o} to {a.To:o}");
                    if(text is "at 3" or "today" or "2 hours ago")Check(a.From<t && a.From>t.AddHours(-30),$"{id} {t:o} {text} is not the nearest: {a.From:o}");
                }catch(Exception e){Check(false,$"{id} {t:o} {text}: {e.Message}");}
            }
        }
}

PastTask Task(string when,string request,TaskOutcome outcome=TaskOutcome.Ended,params string[] steps)=>new(Guid.NewGuid(),request,At(when),At(when).AddSeconds(4),outcome,true,false,true,[..steps]);
var items=new List<PastTask>{
    Task("2026-12-28 11:00","Open Spotify"),Task("2026-12-29 14:10","open the Spotify app",TaskOutcome.Complete),
    Task("2026-12-30 09:12","Close Chrome",TaskOutcome.Stopped),Task("2026-12-30 09:20","open settings and click Next",TaskOutcome.Failed,"Opened Settings","Clicked Button “Next”"),
    Task("2026-12-30 09:21","scroll down"),Task("2026-12-30 09:22","scroll down"),Task("2026-12-30 15:05","open Paint",TaskOutcome.Complete,"Opened Paint")};
string Ask(string text,IReadOnlyList<PastTask>? list=null)=>TaskRecall.Read(text,now,zone) is {} a?TaskRecall.Answer(a,list??items,now,zone):"no";
void Says(string text,string expected,IReadOnlyList<PastTask>? list=null){string said=Ask(text,list);Check(said==expected,text+": "+said);}
Says("what did you do this morning","You asked for 4 things this morning:\n09:12 · Close Chrome (you stopped it)\n09:20 · open settings and click Next (stopped by a problem)\n09:21 · scroll down · 2 times");
Says("what did I ask you at 3","You asked for 1 thing around 15:00:\n15:05 · open Paint");
Says("what did you do since monday","You asked for 7 things since monday:\nMonday 11:00 · Open Spotify\nyesterday 14:10 · open the Spotify app\ntoday 09:12 · Close Chrome (you stopped it)\ntoday 09:20 · open settings and click Next (stopped by a problem)\ntoday 09:21 · scroll down · 2 times\ntoday 15:05 · open Paint");
Says("when did you last open Spotify","“open the Spotify app” was yesterday at 14:10. I have it 2 times in the last 7 days.");
Says("when did I last start Spotify","“open the Spotify app” was yesterday at 14:10. I have it 2 times in the last 7 days.");
Says("did you open Spotify this morning","I have no “open spotify” saved this morning. What you did yourself isn’t in my history.");
Says("when did you last close Spotify","I have no “close spotify” saved in the last 7 days. What you did yourself isn’t in my history.");
Says("when did you click Next","“open settings and click Next” was today at 09:20 (stopped by a problem).");
Says("when did I search for flowers","I don’t save the words you search for, play, write or send, so I can’t look that up.");
Says("what was the last thing you did","The last thing you asked for was “open Paint”, today at 15:05.\nOpened Paint");
Says("what did you do yesterday morning","I have nothing saved yesterday morning. I only save requests to do something.");
Says("what did you do 9 days ago","I only keep the last 7 days, so I can’t look that far back.");
Says("what did you do this evening","That time hasn’t come yet.");
Says("what was the last thing you did","I have nothing saved from the last 7 days.",[]);
var many=Enumerable.Range(0,20).Select(i=>Task($"2026-12-30 10:{i:00}","open app "+i)).ToList();
Check(Ask("what did you do today",many) is var long_ && long_.StartsWith("You asked for 20 things today. These are the last 8:\n") && long_.Split('\n').Length==9 && long_.EndsWith("app 19"),"a long list is cut: "+long_);
// Something with only one known word finds nothing by itself.
Check(!Ask("when did you open the app").StartsWith("“"),"no name, no match: "+Ask("when did you open the app"));

// A full store stays under the size that can be read back.
string folder=Directory.CreateTempSubdirectory().FullName;
try{
    var clock=now;var store=new TaskHistory(Path.Combine(folder,"h.bin"),d=>d,d=>d,()=>clock);store.TurnOn();
    for(int i=0;i<TaskHistory.Capacity;i++){
        var id=store.Begin("open "+new string('é',290))!.Value;
        if(i>=TaskHistory.Capacity-3)for(int s=0;s<TaskHistory.StepCapacity;s++)store.Add(id,new("Opened a program with a long name",true));
        clock=clock.AddSeconds(1);
    }
    long size=new FileInfo(Path.Combine(folder,"h.bin")).Length;
    Check(store.List().Count==TaskHistory.Capacity && size*2<TaskHistory.MaxBytes,"a full history is "+size+" bytes");
}finally{Directory.Delete(folder,true);}
Console.WriteLine($"{passed} passed, {failed} failed");
return failed==0?0:1;
