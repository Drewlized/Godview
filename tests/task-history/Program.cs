using DrewOrbit;

int passed=0;
void Check(bool ok,string name){
    if(!ok)throw new Exception(name);
    passed++;
}
bool Private(string text)=>text.Contains("delete",StringComparison.OrdinalIgnoreCase) || text.Contains("bank",StringComparison.OrdinalIgnoreCase);

foreach(var (text,expected) in new (string,string?)[]{
    ("Turn on task history","on"),("please enable my task history.","on"),("turn task history off","off"),
    ("Clear my task history","clear"),("Show me my task history","show"),
    ("Resume my last task","resume"),("Could you pick up where we left off?","resume"),("continue the interrupted request","resume"),
    ("resume",null),("resume task",null),("continue",null),("resume the video",null),("don't resume my last task",null),
    ("don't turn on task history",null),("clear my browser history",null),("show history",null),("resume my last task and send it",null)})
    Check(TaskHistoryRules.Command(text)==expected,"command: "+text);

foreach(var (description,text,repeatable) in new[]{
    ("Click Button “Next” in Letter to Sam","Clicked Button “Next”",false),
    ("Click Button “Delete account” in Settings","Clicked a Button",false),
    ("Click Hyperlink “My bank statement” in Chrome","Clicked a Hyperlink",false),
    ("Click Hyperlink “Private forum title” in Chrome","Clicked a Hyperlink",false),
    ("Click TabItem “Inbox for Sam” in Chrome","Clicked a TabItem",true),
    ("Click ListItem “Sam Smith” in Mail","Clicked a ListItem",false),
    ("Click CheckBox “Dark mode” in Settings","Clicked a CheckBox",false),
    ("Click Button “Alex: the test was positive” in Mail","Clicked a Button",false),
    ("Click Button “Sam” in Mail","Clicked a Button",false),("Click Button “Save Sam's letter” in Word","Clicked a Button",false),
    ("Click MenuItem “save as…” in Word","Clicked MenuItem “Save as”",false),("Click Button “Save (Ctrl+S)” in Word","Clicked Button “Save”",false),
    ("Click Button “Delete” in Mail","Clicked Button “Delete”",false),("Click Hyperlink “Next” in Chrome","Clicked a Hyperlink",false),
    ("Click TabItem “bank” in Chrome","Clicked a TabItem",false),
    ("Click 12.5%, 40% in Paint","Clicked a point",false),
    ("Type “meet me at noon” in Notepad","Typed text",false),
    ("Press Enter in Chrome","Pressed Enter",false),("Press Space in Chrome","Pressed Space",false),
    ("Press PageDown in Chrome","Pressed PageDown",false),("Scroll down in Secret plan","Scrolled",true),
    ("Switch to Secret plan - Word","Switched windows",true),("Open Paint","Opened Paint",true),
    ("Open G-Helper (may apply saved hardware settings)","Opened G-Helper",true),
    ("Drag ListItem “a” onto ListItem “b” in Files","Dragged an item",false),("Double-click ListItem “diary.docx” in Files","Double-clicked an item",false),
    ("Right-click ListItem “Sam” in Files","Right-clicked an item",false),("Pinch “a” in Files","Did another step",false)}){
    var step=TaskHistoryRules.Step(description,Private);
    Check(step.Text==text && step.Repeatable==repeatable,"step: "+description+" → "+step);
}

foreach(var (said,kept) in new[]{
    ("open notepad and type marmalade sandwich","open notepad and type …"),("Type hello","Type …"),
    ("open mail then send lunch is at noon to Sam","open mail then send …"),("open chrome, message Sam that I am late","open chrome, message …"),
    ("rename the folder to Taxes","rename …"),("open the page called Family plan","open the page called …"),
    ("search for “my own words” on this page","search for …"),("open \"half quoted","open “…”"),
    ("copy the second link","copy …"),
    ("open paint and switch to photos","open paint and switch to photos"),("open the text editor","open the text editor"),
    ("search for herons","search for …"),("enter","enter"),
    ("search google for herons","search google for …"),("search the web for herons","search the web for …"),
    ("search YouTube for herons","search YouTube for …"),("search herons","search …"),("google herons","google …"),
    ("open chrome and google herons","open chrome and google …"),("look up herons","look up …"),("look herons up","look …"),
    ("could you maybe search herons","could you maybe search …"),("do a google search for herons","do a google search for …"),
    ("open youtube and find herons","open youtube and find …"),("play herons on youtube","play …"),
    ("show me pictures of herons","show me …"),("open a page about herons","open a page about …"),
    ("open google","open google"),("open chrome, I want you to google herons","open chrome, I want you to google …"),("open google chrome","open google chrome"),("click the search box","click the search box")}){
    var once=TaskHistoryRules.Keep(said);
    Check(once==(kept,said==kept),"kept: "+said+" → "+once);
    Check(TaskHistoryRules.Keep(once.Text).Text==once.Text,"applying the rules again changes nothing: "+said);
}

string folder=Path.Combine(Path.GetTempPath(),"task-history-"+Guid.NewGuid().ToString("N"));
string path=Path.Combine(folder,"history.bin");
var now=new DateTimeOffset(2026,12,30,12,0,0,TimeSpan.Zero);
byte[] Flip(byte[] data)=>data.Select(b=>(byte)(b^0x5A)).ToArray();
TaskHistory Open()=>new(path,Flip,Flip,()=>now);
try{
    var store=Open();
    Check(!store.Enabled && store.Begin("open paint")==null && !File.Exists(path),"off by default and nothing written");
    store.TurnOn();
    Check(store.Enabled && store.List().Count==0,"turning on starts empty");

    var id=store.Begin("open paint and switch to photos")!.Value;
    Check(TaskHistoryRules.Resume(TaskHistoryRules.Unfinished(store.List()),now).Request==null,"unrecorded steps are never repeated");
    store.Trace(id);
    store.Add(id,new("Opened Paint",true));
    // A second instance stands in for restarting after a crash.
    var restarted=Open();
    var found=TaskHistoryRules.Unfinished(restarted.List());
    Check(found?.Id==id && found.Outcome==TaskOutcome.Interrupted,"an unfinished task survives a restart");
    Check(TaskHistoryRules.Resume(found,now).Request=="open paint and switch to photos","safe steps can start again");
    Check(TaskHistoryRules.Resume(found,now.AddHours(13)).Request==null,"an old task is not restarted by surprise");
    restarted.Add(id,new("Typed text",false));
    for(int i=0;i<TaskHistory.StepCapacity+5;i++)restarted.Add(id,new("Scrolled",true));
    found=TaskHistoryRules.Unfinished(restarted.List())!;
    Check(found.Steps.Count==TaskHistory.StepCapacity && !found.Steps.Contains("Typed text"),"old steps are trimmed");
    Check(TaskHistoryRules.Resume(found,now) is {Request:null} blocked && blocked.Reply.Contains("shouldn’t repeat"),"a trimmed change still blocks a repeat");
    restarted.Finish(id,TaskOutcome.Complete);
    restarted.Finish(id,TaskOutcome.Ended);
    Check(restarted.List().Single().Outcome==TaskOutcome.Complete && TaskHistoryRules.Unfinished(restarted.List())==null,"a completed task stays completed");

    now=now.AddMinutes(1);
    var direct=store.Begin("open youtube")!.Value;
    store.Finish(direct,TaskOutcome.Ended);
    Check(TaskHistoryRules.Unfinished(store.List())==null,"an answered direct request is not unfinished");
    now=now.AddMinutes(1);
    var older=store.Begin("scroll down")!.Value;store.Trace(older);
    now=now.AddMinutes(1);
    var newer=store.Begin("open notes")!.Value;store.Trace(newer);
    Check(TaskHistoryRules.Unfinished(store.List())?.Id==newer,"the newest unfinished task is chosen");
    store.Remove(newer);
    Check(TaskHistoryRules.Unfinished(store.List())?.Id==older,"a resumed task leaves the list");
    string shown=TaskHistoryRules.Describe(store.List(),now);
    Check(shown.Contains("Interrupted · 1 min ago · scroll down") && shown.Contains("Reported complete"),"history is readable");

    var longId=store.Begin(new string('a',400))!.Value;store.Trace(longId);
    Check(TaskHistoryRules.Resume(TaskHistoryRules.Unfinished(store.List()),now).Request==null,"a shortened request is never replayed");

    for(int i=0;i<TaskHistory.Capacity+5;i++){now=now.AddSeconds(1);store.Begin("open app "+i);}
    Check(store.List().Count==TaskHistory.Capacity,"the list is bounded");
    int OnDisk()=>System.Text.Json.JsonSerializer.Deserialize<PastTasks>(Flip(File.ReadAllBytes(path)))!.Items.Count;
    now=now.AddDays(8);
    Check(OnDisk()==TaskHistory.Capacity,"expired entries are still in the file before it is read");
    Check(store.List().Count==0 && OnDisk()==0,"reading the list removes expired entries from the file");
    store.Begin("open paint");
    now=now.AddDays(6);store.Begin("open notes");now=now.AddDays(2);
    Open().Prune();
    Check(OnDisk()==1 && store.List().Single().Request=="open notes","starting up removes only expired entries");
    var saved=File.GetLastWriteTimeUtc(path);
    File.WriteAllText(path+".left.tmp","partial");
    Open().Prune();store.List();
    Check(File.GetLastWriteTimeUtc(path)==saved && Directory.GetFiles(folder,"*.tmp").Length==0,"nothing is rewritten when nothing expired");

    File.WriteAllBytes(path,Flip(System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(new PastTasks(1,[
        new(Guid.NewGuid(),"search for herons",now,now,TaskOutcome.Interrupted,true,false,true,["Clicked Button “Alex: hello”","Clicked Button “Next”","Scrolled"])]))));
    Open().Prune();
    var older2=System.Text.Json.JsonSerializer.Deserialize<PastTasks>(Flip(File.ReadAllBytes(path)))!.Items.Single();
    Check(older2.Request=="search for …" && !older2.Whole && older2.Steps.SequenceEqual(["Clicked a Button","Clicked Button “Next”","Scrolled"]),"entries from an earlier version lose their private words");
    Check(TaskHistoryRules.Resume(TaskHistoryRules.Unfinished(store.List()),now) is {Request:null} words && words.Reply.Contains("don’t save the words you search for"),"a search asks for its words again");

    var late=store.Begin("open paint")!.Value;
    store.TurnOff();
    store.Add(late,new("Opened Paint",true));store.Finish(late,TaskOutcome.Ended);store.Remove(late);
    Check(!File.Exists(path) && Directory.GetFiles(folder,"*.tmp").Length==0,"turning off during a task deletes everything and stays off");
    store.Prune();
    Check(Directory.GetFiles(folder).Length==0,"starting up writes nothing while history is off");

    store.TurnOn();
    File.WriteAllText(path,"damaged");
    bool rejected=false;
    try{store.Begin("open paint");}catch(System.Text.Json.JsonException){rejected=true;}
    Check(rejected && File.ReadAllText(path)=="damaged","a damaged file is never silently replaced");
    foreach(var read in new Action[]{()=>store.Prune(),()=>store.List()}){
        rejected=false;
        try{read();}catch(System.Text.Json.JsonException){rejected=true;}
        Check(rejected && File.ReadAllText(path)=="damaged","removing old entries leaves a damaged file alone");
    }
    store.Clear();
    Check(store.List().Count==0,"clearing recovers from damage");
    foreach(var (own,seen) in new (string?,string)[]{(null,"open Calculator"),("Hey, can you please open the calculator for me?","Hey, can you please open the calculator for me?"),
        ("I was reading about my rash, so open the calculator","open Calculator (shortened)"),("","open Calculator (shortened)"),
        ("My chest hurts, so open the calculator","open Calculator (shortened)"),("My PIN is 4321, open the calculator","open Calculator (shortened)"),("Um, open the, open the calculator, please.","Um, open the, open the calculator, please.")}){
        store.Clear();store.Begin("open Calculator",own);var kept=store.List()[0];
        Check(kept.Request=="open Calculator" && kept.Whole && kept.Shown==seen,"shown as said: "+kept.Shown);
        Check(TaskHistoryRules.Describe(store.List(),kept.Updated).Contains(seen),"listed as said");
        store.Trace(kept.Id);Check(TaskHistoryRules.Resume(store.List()[0],kept.Updated).Request=="open Calculator","the short form runs again");
    }
    store.Clear();
    using(new FileStream(path+".lock",FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None)){
        bool busy=false;
        try{store.Begin("open paint");}catch(IOException){busy=true;}
        Check(busy,"a second writer waits its turn instead of overwriting");
    }
}finally{if(Directory.Exists(folder))Directory.Delete(folder,true);}
Console.WriteLine($"PASS {passed} task history checks");
