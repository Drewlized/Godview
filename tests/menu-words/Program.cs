using DrewOrbit;
int bad=0,all=0;
string Show(MenuRequest? r)=>r==null?"none":(r.Point!=null?$"[{(r.Background?"background":r.Whole?"cursor":r.Point)}] ":"")+string.Join(" > ",r.Steps)+(r.Near==""?"":" near "+r.Near)+(r.On is bool on?on?" on":" off":"")+(r.Tab?" tab":"")+(r.Sure?"":" unsure");
void Reads(string words,string want){all++;string got=Show(MenuRequest.Read(words));if(!got.Equals(want,StringComparison.OrdinalIgnoreCase)){bad++;Console.WriteLine($"FAIL “{words}”: {got}, wanted {want}");}}
foreach(string line in File.ReadAllLines(args.Length>0?args[0]:"cases.txt")){
    if(line.Trim()=="" || line[0]=='#')continue;
    var p=line.Split(" | ");Reads(p[0],p[1]);
}
void Fits(string said,string shown,int want){all++;int got=MenuRequest.Fits(said,shown);if(got!=want){bad++;Console.WriteLine($"FAIL {said} / {shown}: {got}, wanted {want}");}}
Fits("select all","Select &All\tCtrl+A",3);Fits("select all","Select All Ctrl+A",3);Fits("page setup","Page Set&up...",3);Fits("print","Print...",3);Fits("save as","Save",0);Fits("save","Save As...",1);
Fits("time/date","Time/&Date\tF5",3);Fits("uppercase","UPPERCASE",3);Fits("notepad++","About Notepad++",1);Fits("?","?",3);Fits("copy as path","Copy as path",3);Fits("copy","Paste",0);Fits("new folder","Folder",0);
Fits("special characters","Special Character…",2);Fits("find","Find (F)",3);Fits("edit","Edit",3);Fits("sort by name","Name",0);Fits("rulers","Ruler",2);
void Picks(string said,int want,params string[] shown){all++;int got=MenuRequest.Choose(said,shown);if(got!=want){bad++;Console.WriteLine($"FAIL choose {said}: {got}, wanted {want}");}}
Picks("save",0,"Save","Save As...","Save All");Picks("save",-2,"Save as copy","Save As...");Picks("delete",-1,"Rename","Copy");Picks("rename",-2,"Rename","Rename");Picks("wrap",1,"Font","Word wrap");
// Words as a picture reader gives them: text, left, top, width, height.
DrawnLabel W(string t,float x,float y,float w,float h=10)=>new(t,new(x,y,w,h));
void Is(string what,object? got,object? want){all++;if(!Equals(got,want)){bad++;Console.WriteLine($"FAIL {what}: {got}, wanted {want}");}}
DrawnLabel[] bar=[W("Untitled",10,8,50),W("File",10,40,18),W("Edit",42,40,20),W("Select",76,41,30,9),W("View",120,40,22),W("Image",156,40,30,12),W("Help",200,40,22,12)];
Is("drawn bar",DrawnLabel.InBar("image",bar)?.Box.Left,156f);Is("drawn bar without it",DrawnLabel.InBar("untitled",bar),null);
Is("words on a page are no bar",DrawnLabel.InBar("image",[W("Image",10,40,30),W("of",44,40,10),W("Help",60,40,20)]),null);
DrawnLabel[] list=[W("Scale",30,100,28),W("Image...",61,100,40),W("Ctrl+I",190,100,30),W("Canvas",30,122,36),W("Size...",70,122,30),W("v",8,122,6),W("Duplicate",30,144,44)];
Is("drawn lines",string.Join("|",DrawnLabel.Join(list).Select(l=>l.Text)),"Scale Image...|Ctrl+I|v|Canvas Size...|Duplicate");
// The question names the thing, and a yes counts for that thing only.
MenuThing notes=new("notes.txt","1"),other=new("notes.txt","2");
Is("question",MenuCheck.Question("Delete",notes),"Choose “Delete” for “notes.txt”?");Is("question for several",MenuCheck.Question("Delete",notes with{Count=3}),"Choose “Delete” for 3 selected items, “notes.txt” among them?");
Is("question without a name",MenuCheck.Question("Delete",new("","1")),"Choose “Delete”? I can’t see what it is for.");
Is("same",MenuCheck.Same(notes,new("notes.txt","1")),true);Is("another of the same name",MenuCheck.Same(notes,other),false);Is("one more selected",MenuCheck.Same(notes,notes with{Count=2}),false);Is("never asked",MenuCheck.Same(null,notes),false);
foreach(var (button,owner) in new[]{("Options for City walk","city walk"),("City walk options","city walk"),("More options for Beach trip","beach trip"),("More options",""),("Main menu",""),("Open menu",""),("Action menu for a.txt","a txt")})Is("owner of "+button,MenuCheck.Owner(button),owner);
string Rows(string said,params string[] rows)=>string.Join(",",MenuCheck.Named(said,rows,out bool longer))+(longer?" longer":"");
Is("row",Rows("city walk","City walk 2","City walk"),"1");Is("rows of one beginning",Rows("city","City walk 2","City walk"),"0,1 longer");Is("two rows of one name",Rows("notes","Notes","Notes"),"0,1");Is("only a longer one",Rows("beach","City walk","Beach trip"),"1 longer");Is("no row",Rows("walk","City walk")," longer");
foreach(string l in new[]{"Make public","Deactivate","End process tree","End task","Cash out","Archive","Print","Format...","Quick Print"})Is("lasting "+l,MenuCheck.Lasting(l),true);
foreach(string l in new[]{"Print...","Format","Print Preview","Copy","End","Forward","Rename","Public holidays"})Is("harmless "+l,MenuCheck.Lasting(l),false);
Fits("rotate 180","Rotate 180º",3);Is("mute the player",MenuCheck.Sound("Mute","audio"),true);Is("mute a chat",MenuCheck.Sound("Mute","options"),false);Is("mute a person",MenuCheck.Sound("Mute Anna","audio"),false);
Fits("bookmark manager","Open bookmarks manager…",2);Fits("status bar","Show Status Bar",2);Fits("save","Save As...",1);Fits("recent files","Recent",0);Fits("image properties","Properties",2);Fits("image properties","Layer Properties",0);
foreach(string whole in new[]{"Save","Save As...","Print...","Export PDF","Close","Share"})Is("whole "+whole,MenuCheck.Whole(whole),true);
foreach(string part in new[]{"Print selection","Print pictures","Export selected","Publish selection","Delete items"})Is("not whole "+part,MenuCheck.Whole(part),false);
Is("share a selected file",MenuCheck.Whole("Share","notes.txt"),false);Is("publish with one selected",MenuCheck.Whole("Publish page","About us"),false);Is("save with one selected",MenuCheck.Whole("Save","notes.txt"),true);
Is("print selection lasts",MenuCheck.Lasting("Print selection"),true);Is("print preview",MenuCheck.Lasting("Print Preview"),false);
Is("nothing touched",MenuCheck.Same(new("","nothing"){Touched=()=>false},new("","nothing")),true);Is("touched since",MenuCheck.Same(new("","nothing"){Touched=()=>true},new("","nothing")),false);
Is("a letter",SinceAsked.Matters('A',false,false,false),true);Is("a shortcut of the program",SinceAsked.Matters('A',true,false,false),true);Is("GODVIEW's own shortcut",SinceAsked.Matters(0x20,true,true,false),false);
Is("marking words",SinceAsked.Matters(0x25,true,false,true),true);Is("Ctrl alone",SinceAsked.Matters(0x11,true,false,false),false);Is("Enter",SinceAsked.Matters(13,false,false,false),true);
foreach(var (drawn,said) in new[]{("Rotate 900 counter-clockwise","Rotate 90° counter-clockwise"),("Rotate 1800","rotate 180"),("Rotate 90o clockwise","rotate 90 clockwise")})Fits(said,DrawnLabel.Degrees(drawn),3);
foreach(string same in new[]{"Zoom 1800","Rotate 9000","900 px"})Is("no degrees in "+same,DrawnLabel.Degrees(same),same);
Is("drawn bar with a lost letter",DrawnLabel.InBar("help",[W("File",10,40,18),W("Edit",42,40,20),W("View",80,40,22),W("Hel",120,40,18)])?.Box.Left,120f);
Is("whole window",MenuCheck.Whole("Save as...\tCtrl+Shift+S"),true);Is("one thing",MenuCheck.Whole("Delete"),false);Is("question for the window",MenuCheck.Question("Save as",new("","window file Plan")),"Choose “Save as”?");
Fits("about","About GIMP",2);Fits("about","Copy",0);
Console.WriteLine($"{(bad==0?"PASS":"FAIL")} menu words {all-bad} of {all}");return bad==0?0:1;
