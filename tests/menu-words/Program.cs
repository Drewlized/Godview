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
Console.WriteLine($"{(bad==0?"PASS":"FAIL")} menu words {all-bad} of {all}");return bad==0?0:1;
