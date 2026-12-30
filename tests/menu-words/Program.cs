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
Console.WriteLine($"{(bad==0?"PASS":"FAIL")} menu words {all-bad} of {all}");return bad==0?0:1;
