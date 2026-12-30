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
    ("Click CheckBox “Dark mode” in Settings","Clicked CheckBox “Dark mode”",false),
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
    ("search for “my own words” on this page","search for “…” on this page"),("open \"half quoted","open “…”"),
    ("copy the second link","copy …"),
    ("open paint and switch to photos","open paint and switch to photos"),("open the text editor","open the text editor"),
    ("search for herons","search for herons"),("enter","enter")})
    Check(TaskHistoryRules.Keep(said)==(kept,said==kept),"kept: "+said+" → "+TaskHistoryRules.Keep(said));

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
    now=now.AddDays(8);
    Check(store.List().Count==0,"entries expire after seven days");

    var late=store.Begin("open paint")!.Value;
    store.TurnOff();
    store.Add(late,new("Opened Paint",true));store.Finish(late,TaskOutcome.Ended);store.Remove(late);
    Check(!File.Exists(path) && Directory.GetFiles(folder,"*.tmp").Length==0,"turning off during a task deletes everything and stays off");

    store.TurnOn();
    File.WriteAllText(path,"damaged");
    bool rejected=false;
    try{store.Begin("open paint");}catch(System.Text.Json.JsonException){rejected=true;}
    Check(rejected && File.ReadAllText(path)=="damaged","a damaged file is never silently replaced");
    store.Clear();
    Check(store.List().Count==0,"clearing recovers from damage");
    using(new FileStream(path+".lock",FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None)){
        bool busy=false;
        try{store.Begin("open paint");}catch(IOException){busy=true;}
        Check(busy,"a second writer waits its turn instead of overwriting");
    }
}finally{if(Directory.Exists(folder))Directory.Delete(folder,true);}
Console.WriteLine($"PASS {passed} task history checks");
