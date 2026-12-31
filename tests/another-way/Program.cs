using System.Drawing;
using DrewOrbit;

// The other ways on a stand-in window: what is tried, in which order, how often, and when it ends.
int passed=0;
void Check(bool ok,string name){
    if(!ok)throw new Exception("FAIL "+name);
    passed++;Console.WriteLine("PASS "+name);
}
static bool Lasting(string s)=>s.Contains("delete",StringComparison.OrdinalIgnoreCase) || s.Contains("send",StringComparison.OrdinalIgnoreCase);
static KnownStep Press(string name,string role="Button",int wait=3000)=>new(KnownDo.Press,[name],role,Then:new(See:["Ready"]),Wait:wait);
static WayControl C(string name,string kind="Button",bool on=true,bool shown=true,bool? open=null,bool picked=false,string keys="",bool page=false)=>new(name,kind,new(0,0,9,9),on,shown,open,picked,keys,page);
static WayView V(params WayControl[] c)=>new("app",false,false,0,c);
// Every way in the order it would be tried, if none of them helps.
static (string Tried,WayEnd End) All(WayView v,KnownStep s,bool questions=true){
    var tried=new HashSet<string>();var list=new List<string>();
    for(int i=0;i<60;i++){
        if(Ways.Next(v,s,tried,null,0,0,questions,out var end) is not {} way)return (string.Join(", ",list),end);
        if(!tried.Add(way.Mark))throw new Exception("tried twice: "+way.Mark);
        list.Add(way.Do+(way.At==null?"":" "+way.At.Name)+(way.Key.Length>0?" "+way.Key:""));
    }
    throw new Exception("It goes round in circles.");
}
void Order(string what,WayView v,KnownStep s,string want,WayEnd end=WayEnd.Missing,bool questions=true){
    var got=All(v,s,questions);
    Check(got==(want,end),$"{what}: {(want.Length==0?"nothing":want)}, {end}"+(got==(want,end)?"":" but got "+got));
}
WayControl M(string name)=>C(name,"MenuItem",open:false);

Order("a zoom command",V(M("File"),M("Edit"),M("View"),M("Help")),Press("Zoom out"),"Open View, Open File, Open Edit, Open Help");
Order("a font command",V(M("File"),M("View"),M("Format")),Press("Font..."),"Open Format, Open File, Open View");
Order("“More” before a menu that says nothing",V(M("Extras"),C("More")),Press("Crop"),"Open More, Open Extras");
Order("tabs, without the one that is chosen",V(C("General","TabItem",picked:true),C("Sounds","TabItem"),C("Mouse","TabItem")),Press("Play chime"),"Tab Sounds, Tab Mouse");
Order("greyed out: it only waits, whatever else is there",V(C("Paste",on:false),M("Edit"),C("More")),Press("Paste"),"Wait grey",WayEnd.Grey);
Order("scrolled away: shown first",V(C("Details",shown:false),M("View")),Press("Details"),"Show Details, Open View");
Order("there, and still not usable",V(C("Library"),M("File")),Press("Library"),"Show Library, There, Wait covered",WayEnd.Covered);
Order("a usual other name",V(C("Settings"),C("Library")),Press("Preferences"),"Name Settings");
Order("two with a usual other name: neither",V(C("Settings"),C("Options")),Press("Preferences"),"");
Order("a number after the name",V(C("Photos (3)")),Press("Photos"),"Name Photos (3), Show Photos (3), There, Wait covered",WayEnd.Covered);
Order("a longer name, with a question",V(C("Family photos")),Press("Photos"),"Name Family photos");
Order("a longer name, when nothing may be asked",V(C("Family photos"),M("View")),Press("Photos"),"",WayEnd.Near,false);
Order("another action with that word is no other name",V(C("Clear recent")),Press("Recent"),"");
Order("another kind of control, with a question",V(C("Albums","Hyperlink")),Press("Albums"),"Name Albums");
Order("a shortcut that is the same everywhere",V(M("Edit")),Press("Find"),"Key Ctrl+F, Open Edit");
Order("a shortcut that the app names itself",V(C("Ruler",shown:false,keys:"Ctrl+R"),M("View")),Press("Ruler"),"Show Ruler, Key Ctrl+R, Open View");
Order("a shortcut that is not allowed is not used",V(C("Ruler",shown:false,keys:"Ctrl+W")),Press("Ruler"),"Show Ruler");
Order("a shortcut is never a way around grey",V(C("Find",on:false)),Press("Find"),"Wait grey",WayEnd.Grey);
Order("F5 puts the date into Notepad",new("notepad",false,false,0,[]),Press("Refresh"),"");
Order("the app’s own search comes last",V(C("Find a setting","Edit"),M("Extras")),Press("Night light"),"Open Extras, Search Find a setting");
Order("an ordinary field is no search",V(C("Playlist name","Edit")),Press("Night light"),"");
Order("a page: its own menus, not those of the browser",new("msedge",true,false,1,[C("Settings and more",open:false),C("Other page","TabItem"),C("More options",open:false,page:true),C("Search","Edit",page:true)]),Press("Sort by name"),"Page, Open More options");
// From the second review: places that belong to something else.
WayView Web(params WayControl[] c)=>new("chrome",true,false,0,c);
foreach(var (want,own) in new[]{("Previous","Back"),("Home page","Home"),("Options","Settings"),("Favourites","Bookmarks"),("Search","Find")})
    Order($"a page without “{want}”: the browser’s own “{own}” is no other name for it",Web(C(own),C("Library",page:true)),Press(want),"");
Order("another name inside the page still counts",Web(C("Settings"),C("Settings",page:true)),Press("Preferences"),"Name Settings");
foreach(string what in new[]{"History","Downloads","Refresh","Reload","Full screen","Zoom in","Find"})Order($"“{what}” of a page is no shortcut of the browser",Web(C("Library",page:true)),Press(what),"");
Order("words that only a browser has",Web(),Press("Address bar"),"Key Ctrl+L");
Order("the browser’s own menu is not opened for a page",Web(C("Settings and more",open:false),C("History",open:false)),Press("Recent"),"");
Order("“Back” is not “Previous”",V(C("Back")),Press("Previous"),"");
foreach(string app in new[]{"notepad","explorer","Code","WindowsTerminal","Slack","ms-teams"})
    Order($"tabs of {app} are other documents",new(app,false,false,0,[C("One","TabItem",picked:true),C("Two","TabItem")]),Press("Budget"),"");
Order("tabs with the names of files",V(C("letter.txt","TabItem",picked:true),C("taxes.txt","TabItem")),Press("Save"),"");
Order("tabs that can be closed",V(C("One","TabItem",picked:true),C("Two","TabItem"),C("Close tab")),Press("Save"),"");
Order("tabs that can be added",V(C("One","TabItem",picked:true),C("Two","TabItem"),C("New Tab")),Press("Save"),"");
Order("sheets of Excel, and its ribbon",new("EXCEL",false,false,0,[C("Home","TabItem",picked:true),C("Data","TabItem"),C("Costs","TabItem")]),Press("Sort"),"Tab Data");
foreach(string more in new[]{"More storage","More coins","More like this","Others","More from Anna"})Order($"“{more}” is no menu",V(C(more)),Press("Rename"),"");
foreach(string more in new[]{"More","More options","More actions","More tools","…"})Order($"“{more}” is a menu",V(C(more)),Press("Rename"),"Open "+more);
foreach(string field in new[]{"Search","Find","Search all songs","Filter","Type to search"})Order($"“{field}” may look for songs or people",V(C(field,"Edit")),Press("Library"),"");
foreach(string field in new[]{"Search settings","Search commands","Search box, Find a setting","Tell me what you want to do"})Order($"“{field}” looks for commands",V(C(field,"Edit")),Press("Night light"),"Search "+field);

Order("a yes, OK or Allow is not opened to look",V(C("Allow",open:false),C("Continue",open:false)),Press("Library"),"");
Order("a drop-down list only for a list item",V(C("Size","ComboBox",open:false)),Press("Large"),"");
Order("a drop-down list for a list item",V(C("Size","ComboBox",open:false)),Press("Large","ListItem"),"Open Size");
Order("loading: wait first",new("app",false,true,0,[C("Library",on:false)]),Press("Library"),"Wait busy, Wait grey",WayEnd.Grey);
{
    var view=V(M("File"),M("Zoom"),C("Other"));
    var before=new HashSet<string>{"MenuItem|File","Button|Other"};
    Check(Ways.Next(view,Press("Zoom in"),[],before,1,1,true,out _) is {Do:WayDo.Open,At.Name:"Zoom"},"inside a menu, only what the menu brought is opened");
    Check(Ways.Next(view,Press("Zoom in"),[],before,Ways.Deep,1,true,out _)==null,"a menu in a menu in a menu is not opened");
}
Check(Ways.Plain("Zoom in\tCtrl+Plus")=="zoom in" && Ways.Plain("&Save as...")=="save as" && Ways.Plain("Photos (3)")=="photos" && Ways.Plain("Bold (Ctrl+B)")=="bold" && Ways.Plain("Version (beta test)")=="version beta test","what is no part of a name");
{
    var rnd=new Random(7);string[] names=["Zoom in","View","More","Settings","Photos (3)","Find","Search","Paste","Edit","Crop"],kinds=["Button","MenuItem","TabItem","Edit","ListItem","Hyperlink","ComboBox"];
    for(int i=0;i<20_000;i++){
        var v=new WayView(rnd.Next(2)==0?"notepad":"chrome",rnd.Next(2)==0,rnd.Next(4)==0,rnd.Next(3),Enumerable.Range(0,rnd.Next(9)).Select(_=>C(names[rnd.Next(10)],kinds[rnd.Next(7)],rnd.Next(4)>0,rnd.Next(4)>0,new bool?[]{null,true,false}[rnd.Next(3)],rnd.Next(3)==0,rnd.Next(5)==0?"Ctrl+Q":"",rnd.Next(2)==0)).ToArray());
        All(v,Press(names[rnd.Next(10)],kinds[rnd.Next(7)]),rnd.Next(2)==0);
    }
    Check(true,"20,000 random windows: every way once, and always an end");
}

// The loop with a window that folds, scrolls and switches off.
(FastResult R,FastLoop Loop,Room Room,long Ms) Go(Room room,KnownStep[] steps,bool on=true,bool ask=true,CancellationToken token=default,FastNotes? notes=null){
    var loop=new FastLoop(room.Desk,null,Lasting,room.Desk.Clock,on?room:null);
    var r=room.Desk.Clock.Run(()=>loop.Carry(steps,ask,notes??new(),token));
    return (r,loop,room,room.Desk.Clock.Now);
}
Room Menus(string target="Status bar",string under="View"){
    var room=new Room();
    foreach(string m in new[]{"File","Edit","View"})room.Folder(m,m==under?[target]:[m+" thing"]);
    room.Desk.On[target]=()=>room.Desk.Show("Ready",new(500,10,40,20));
    return room;
}
{
    var (r,loop,room,ms)=Go(Menus(),[Press("Status bar")]);
    Check(r is {Finished:true,Confirmed:true} && room.Desk.Pressed.SequenceEqual(["Status bar"]) && room.Opened.SequenceEqual(["View"]) && loop.Solved==1,$"in a menu: the right one is opened first, then one press, {ms} ms");
    (r,_,room,_)=Go(Menus(),[Press("Status bar")],on:false);
    Check(r.Why==FastWhy.NotFound && room.Opened.Count==0,"without the switch it goes back as before");
}
{
    var (r,loop,room,ms)=Go(Menus("Something"),[Press("Crop picture")]);
    Check(r is {Why:FastWhy.NotFound,Sent:false} && room.Desk.Pressed.Count==0 && room.Opened.Order().SequenceEqual(["Edit","File","View"]) && room.Closed.Count==3 && ms<Ways.StepMs,"nowhere: each menu is opened once and closed again");
    Check(loop.Tried=="I couldn’t find “Crop picture”. I looked in “Edit”, “File” and “View”, and it isn’t there.","and it says so in one line: "+loop.Tried);
}
{
    var room=Menus("Delete all","Edit");room.Desk.Rule=s=>s.Name?[0]=="Delete all"?FastMay.Person:FastMay.Go;
    var (r,_,_,_)=Go(room,[Press("Delete all") with{Then=null}],ask:false);
    Check(!r.Finished && room.Desk.Pressed.Count==0,"what deletes is found and left alone");
}
{
    var room=Menus();room.Desk.Rule=_=>FastMay.Ask;room.Desk.Says=false;bool no=false;
    try{Go(room,[Press("Status bar")]);}catch(OperationCanceledException){no=true;}
    Check(no && room.Desk.Pressed.Count==0,"a press that needs a question today still needs it, and a no ends the job");
}
{
    var room=new Room();room.Grey.Add("Paste");room.Desk.Show("Something",new(10,10,40,20));
    var (r,loop,_,ms)=Go(room,[Press("Paste")]);
    Check(!r.Finished && loop.AppRefuses && loop.Tried=="“Paste” is greyed out, so the app doesn’t allow it now. I waited, and left it alone. That usually means that nothing was copied.","greyed out for good: "+loop.Tried);
    room=new Room();room.Grey.Add("Library");room.Desk.Clock.At(4000,()=>{room.Grey.Clear();room.Desk.Show("Library",new(10,10,40,20));});room.Desk.On["Library"]=()=>room.Desk.Show("Ready",new(500,10,40,20));
    Check(Go(room,[Press("Library",wait:1500)]).R.Confirmed,"greyed out for a while: pressed once it can be");
}
{
    var room=new Room{Busy=true};room.Desk.Clock.At(9000,()=>{room.Busy=false;room.Desk.Show("Library",new(10,10,40,20));});room.Desk.On["Library"]=()=>room.Desk.Show("Ready",new(500,10,40,20));
    Check(Go(room,[Press("Library")]).R.Confirmed,"a page that loads for nine seconds is waited for");
    room=new Room();room.Desk.Show("Library",new(10,10,40,20));
    room.Desk.On["Library"]=()=>{room.Busy=true;room.Desk.Clock.At(room.Desk.Clock.Now+8000,()=>room.Desk.Show("Ready",new(500,10,40,20)));};
    Check(Go(room,[Press("Library",wait:2000)]) is {R.Confirmed:true} && room.Desk.Pressed.Count==1,"a slow result is waited for, with one press");
    room=new Room();room.Desk.Show("Send now",new(10,10,40,20));
    Check(Go(room,[Press("Send now",wait:2000)]) is {R:{Why:FastWhy.NotConfirmed,Sent:true}} && room.Desk.Pressed.Count==1 && room.Opened.Count==0,"after a press with an unknown result nothing else is tried");
}
{
    var room=Menus();room.Stuck=true;
    var (r,loop,_,_)=Go(room,[Press("Crop picture")]);
    Check(!r.Finished && room.Opened.Count==1 && loop.Tried.EndsWith("is still open."),"a menu that does not close ends it: "+loop.Tried);
}
{
    var room=new Room();for(int i=0;i<40;i++)room.Folder("Part "+i,["thing "+i]);
    var (r,loop,_,ms)=Go(room,[Press("Crop picture")]);
    Check(!r.Finished && room.Opened.Count==Ways.Most && loop.Tried.Contains("too long"),"forty menus: "+Ways.Most+" are looked at");
    room=new Room();room.Slow=6000;for(int i=0;i<40;i++)room.Folder("Part "+i,["thing "+i]);
    (r,_,_,ms)=Go(room,[Press("Crop picture")]);
    Check(!r.Finished && ms<Ways.StepMs+15_000,"a slow window: it ends after "+ms+" ms");
}
for(int at=0;at<9000;at+=97){
    var room=Menus("Something");using var stop=new CancellationTokenSource();room.Desk.Clock.At(at,stop.Cancel);
    int n=-1;room.Desk.Clock.At(at,()=>n=room.Opened.Count+room.Desk.Pressed.Count);
    try{Go(room,[Press("Crop picture")],token:stop.Token);}catch(OperationCanceledException){}
    if(n>=0 && room.Opened.Count+room.Desk.Pressed.Count!=n)throw new Exception("FAIL opened after a stop at "+at);
}
Check(true,"“stop” at 93 moments: nothing is opened or pressed afterwards");
for(int at=0;at<9000;at+=97){
    var room=Menus("Something");int n=-1;
    room.Desk.Clock.At(at,()=>{room.Desk.Person_=true;n=room.Opened.Count+room.Desk.Pressed.Count;});
    try{Go(room,[Press("Crop picture")]);}catch(InputTakeoverException){}
    if(n>=0 && room.Opened.Count+room.Desk.Pressed.Count>n)throw new Exception("FAIL opened after the person at "+at);
}
Check(true,"the person at 93 moments: the same");
{
    // A request in the person's own words.
    var room=Menus();var notes=new FastNotes();
    FastPlanner Plan()=>new(_=>Task.FromResult<FastScreen?>(room.Desk.Screen),null,Lasting,room.Desk.Clock,true);
    var loop=new FastLoop(room.Desk,null,Lasting,room.Desk.Clock,room);
    var r=room.Desk.Clock.Run(()=>FastTask.Run("click status bar",Plan(),loop,notes,default));
    Check(r.Finished && room.Desk.Pressed.SequenceEqual(["Status bar"]),"“click status bar”, which is in a menu: "+r.Why);
    foreach(string say in new[]{"open the garage door","go to paris","show me the weather","click status bar and scrap that","why did you click status bar"}){
        room=Menus();r=room.Desk.Clock.Run(()=>FastTask.Run(say,Plan(),new FastLoop(room.Desk,null,Lasting,room.Desk.Clock,room),new(),default));
        Check(!r.Finished && room.Opened.Count==0 && room.Desk.Pressed.Count==0,"no search through the menus for “"+say+"”");
    }
    room=Menus("Something");loop=new FastLoop(room.Desk,null,Lasting,room.Desk.Clock,room);
    r=room.Desk.Clock.Run(()=>FastTask.Run("click crop picture",Plan(),loop,new(),default));
    Check(!r.Finished && room.Opened.Count==3 && loop.Tried.Length>0,"a name that is nowhere is looked for once, not once for every plan");
}
Order("a menu before a button, when nothing points to either",V(C("Colors",open:false),M("Extras")),Press("Crop"),"Open Extras, Open Colors");
{
    // Inside a menu, only what it holds. The chosen tab, the shortcut and the search wait until it is closed.
    var v=V(M("File"),C("Find a setting","Edit"),C("Sounds","TabItem"),C("New thing"));
    Check(Ways.Next(v,Press("Find"),[],["MenuItem|File"],1,1,true,out _)==null,"in an open menu nothing else is tried");
}
{
    // Each step gets few tries, and the whole job too.
    var room=new Room();for(int i=0;i<60;i++)room.Folder("Part "+i,["thing "+i]);
    var loop=new FastLoop(room.Desk,null,Lasting,room.Desk.Clock,room);
    for(int i=0;i<5;i++)room.Desk.Clock.Run(()=>loop.Carry([Press("Crop "+(char)('a'+i))],true,new(),default));
    Check(room.Opened.Count<=Ways.MostJob,"a whole job looks in at most "+Ways.MostJob+" places: "+room.Opened.Count);
}
{
    var room=new Room();room.Desk.Show("Family photos",new(10,10,40,20));room.Desk.On["Family photos"]=()=>room.Desk.Show("Ready",new(500,10,40,20));
    var r=Go(room,[Press("Photos")]).R;
    Check(r.Finished && room.Desk.Questions.SequenceEqual(["I don’t see “Photos”. Use “Family photos” instead?"]),"a longer name is asked about once: "+string.Join(" / ",room.Desk.Questions));
    room=new Room();room.Desk.Show("Family photos",new(10,10,40,20));room.Desk.Says=false;
    try{Go(room,[Press("Photos")]);}catch(OperationCanceledException){}
    Check(room.Desk.Pressed.Count==0,"and not pressed after a no");
}
{
    var room=new Room();room.Tab("General",["one"],true);room.Tab("Sounds",["two"]);room.Tab("Mouse",["three"]);
    var (r,loop,_,_)=Go(room,[Press("Crop picture")]);
    Check(!r.Finished && room.Opened.SequenceEqual(["Sounds","Mouse","General"]),"nothing in the other tabs: the first one is chosen again");
}
{
    // The control comes up in a menu, is pressed, and nothing shows that it worked.
    var room=Menus();room.Desk.On["Status bar"]=()=>{};
    var r=Go(room,[Press("Status bar")]).R;
    Check(r is {Why:FastWhy.NotConfirmed,Sent:true} && room.Desk.Pressed.SequenceEqual(["Status bar"]) && room.Opened.Count==1,"found, pressed once, no result: no second way");
}
{
    // Words of the person ask nothing here. A shortcut that would need a question is passed over, and the menu is tried.
    var room=Menus("Ruler");room.Away="Ruler";room.Desk.Rule=s=>s.Do==KnownDo.Key?FastMay.Ask:FastMay.Go;
    var loop=new FastLoop(room.Desk,null,Lasting,room.Desk.Clock,room);
    var r=room.Desk.Clock.Run(()=>FastTask.Run("click ruler",new FastPlanner(_=>Task.FromResult<FastScreen?>(room.Desk.Screen),null,Lasting,room.Desk.Clock,true),loop,new(),default));
    Check(r.Finished && room.Desk.Questions.Count==0 && room.Desk.Pressed.SequenceEqual(["Ruler"]),"a shortcut that needs a question is passed over");
}
foreach(string was in new[]{"","my own words"}){
    var room=new Room();room.Desk.Show("Find a setting","Edit",new(10,10,90,20));room.Desk.Texts["Find a setting"]=was;
    room.Desk.On["Find a setting"]=()=>room.Desk.Show("Night light","ListItem",new(10,60,90,20));room.Desk.On["Night light"]=()=>room.Desk.Show("Ready",new(500,10,40,20));
    var r=Go(room,[Press("Night light")]).R;
    Check(was==""?r.Finished:!r.Finished && room.Desk.Texts["Find a setting"]==was,was==""?"the app’s own search finds it":"a search field with something in it is left alone");
}
{
    // A menu that the rules keep shut is named at the end, and the others are still looked at.
    var room=Menus("Ruler");foreach(string m in room.Folders)room.Locked.Add(m);
    var r=Go(room,[Press("Ruler")]);
    Check(!r.R.Finished && room.Opened.Count==0 && r.Loop.Tried.Contains("didn’t open") && r.Loop.Tried.Contains(room.Folders[0]),"a menu that stays shut is named: "+r.Loop.Tried);
}
foreach(bool there in new[]{true,false}){
    // The window says that it did not scroll. Only a new look tells.
    var room=new Room();room.Hidden="Ruler";room.Desk.Show("Library","Button",new(10,10,60,20));
    room.Desk.On["Ruler"]=()=>room.Desk.Show("Ready",new(500,10,40,20));
    room.OnShow=()=>{if(there){room.Hidden="";room.Desk.Show("Ruler","Button",new(10,90,60,20));}};
    var r=Go(room,[Press("Ruler")]);
    Check(r.R.Finished==there && room.Shown==1,there?"looked at again although the window said no":"scrolled to only once");
}
Console.WriteLine(passed+" checks passed.");

// The stand-in window with folders of controls that are not on the screen.
sealed class Room:IFastWays{
    internal readonly Desk Desk=new();
    readonly Dictionary<string,string[]> inside=[];
    readonly HashSet<string> open=[];
    internal readonly HashSet<string> Grey=[];
    internal readonly List<string> Opened=[],Closed=[];
    internal bool Busy,Stuck;internal string Away="",Hidden="";internal int Shown;internal Action OnShow=()=>{};internal readonly HashSet<string> Locked=[];internal string[] Folders=>[..inside.Keys];internal int Slow=50;
    int row;
    Rectangle Next()=>new(10,60+30*(row++%22),60,20);
    internal void Folder(string name,string[] what){inside[name]=what;Desk.Show(name,"Button",Next());}
    string? tab;readonly Dictionary<string,string[]> tabs=[];
    internal void Tab(string name,string[] what,bool on=false){tabs[name]=what;Desk.Show(name,"TabItem",Next());if(on){tab=name;foreach(string s in what)Desk.Show(s,"Button",new(300,400,60,20));}}
    async Task Take(CancellationToken t){if(!Desk.SameWindow())throw new Exception("another window");await Task.Delay(TimeSpan.FromMilliseconds(Slow),Desk.Clock,t);t.ThrowIfCancellationRequested();if(!Desk.SameWindow())throw new Exception("another window");}
    public async Task<WayView?> Survey(CancellationToken t){
        await Task.Delay(TimeSpan.FromMilliseconds(Slow),Desk.Clock,t);
        return new("app",false,Busy,0,[..Desk.Screen.Controls.Select(c=>new WayControl(c.Name,c.Kind,Open:inside.ContainsKey(c.Name)?open.Contains(c.Name):null,Picked:c.Name==tab)),..Grey.Select(g=>new WayControl(g,"Button",Enabled:false)),..Away==""?Array.Empty<WayControl>():[new(Away,"Button",Shown:false,Keys:"Ctrl+R")],..Hidden==""?Array.Empty<WayControl>():[new(Hidden,"Button",Shown:false)]]);
    }
    public Task<bool> Show(WayControl c,CancellationToken t){Shown++;OnShow();return Task.FromResult(false);}
    public Task<bool> Page(int part,bool first,string name,CancellationToken t)=>Task.FromResult(false);
    public Task Return(int part,CancellationToken t)=>Task.CompletedTask;
    public async Task<bool> Open(WayControl c,CancellationToken t){await Take(t);if(Locked.Contains(c.Name))return false;if(tabs.TryGetValue(c.Name,out var page)){foreach(string s in tabs[tab!])Desk.Hide(s);tab=c.Name;Opened.Add(tab);foreach(string s in page)Desk.Show(s,"Button",new(300,400,60,20));return true;}if(!open.Add(c.Name))throw new Exception("FAIL opened twice: "+c.Name);Opened.Add(c.Name);foreach(string s in inside[c.Name])Desk.Show(s,"Button",new(300,60+Opened.Count%20*30,60,20));return true;}
    public async Task<bool> Close(WayControl c,CancellationToken t){await Take(t);if(Stuck)return false;open.Remove(c.Name);Closed.Add(c.Name);foreach(string s in inside[c.Name])Desk.Hide(s);return true;}
    public Task Clear(KnownStep f,CancellationToken t)=>Task.CompletedTask;
    public Task<string?> Front(WayControl c,CancellationToken t)=>Task.FromResult<string?>("");
}
