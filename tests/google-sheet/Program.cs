// Google Sheets by voice, on a made-up page that answers the way the real one did. Pure code, runs anywhere.
using DrewOrbit;
int passed=0,failed=0;
void Check(bool ok,string what){if(ok)passed++;else{failed++;Console.WriteLine("FAIL "+what);}}
void Same(string? got,string want,string what)=>Check(got==want,what+"\n   got  "+got+"\n   want "+want);
MadeUpPage page=null!;GoogleSheet sheet=null!;JobChange[] changes=[];
const string start="Item|Price|Shop / Pen|2.5|North / Desk|150|South / Lamp|30|North";
void Fresh(string cells=start){page=new();int r=1;foreach(string row in cells.Split(" / ")){int c=1;foreach(string v in row.Split('|')){if(v!="")page.In[(r,c)]=v;c++;}r++;}page.Go("A2");sheet=new(key=>key==null || key==page.Key?page:null);changes=[];}
string Do(string text)
{
    var asked=DirectRequest.Read(text,FrontApp.Excel,DateTime.Now)??throw new Exception("not read: "+text);
    var said=new List<string>();var all=new List<JobChange>();
    foreach(var job in asked.Sheets){
        DirectStep step;try{step=new ExcelJobs(sheet,7).Prepare(job);}catch(InvalidOperationException e){said.Add("! "+e.Message);break;}
        if(step.NotMine)return "not mine";
        while(step.Question!=null){said.Add(step.Question);if(step.Yes is {} yes)step=yes();else step=step with{Question=null};}
        if(step.Run==null){said.Add(step.Reply??"nothing");break;}
        var (report,_)=step.Run(()=>{});all.AddRange(report.Changes);said.Add(report.Text);if(!report.Complete)break;
    }
    changes=all.ToArray();Check(page.Held==0 && page.Clipboard=="mine","the clipboard is given back after: "+text);return string.Join(" | ",said);
}
string Back(){try{foreach(var c in changes.Reverse())if(ExcelJobs.PutBack(sheet,c) is {} why)return why;return changes.Length==0?"nothing to undo":"back";}catch(InvalidOperationException e){return e.Message;}}
void Undone(string what){Same(Back(),"back","undo of "+what);Same(page.All(),start,"as before "+what);Same(page.At,"A2","the cursor is where it was");}

// Addresses
Same(GoogleSheet.KeyOf("docs.google.com/spreadsheets/d/1BxiMVs0XRA5nFMdKvBdBZjgmUUqptlbs74OgvE2upms/edit?gid=0#gid=0"),"https://docs.google.com/spreadsheets/d/1BxiMVs0XRA5nFMdKvBdBZjgmUUqptlbs74OgvE2upms#gid=0","the address in Chrome");
Same(GoogleSheet.KeyOf("https://docs.google.com/spreadsheets/u/0/d/1BxiMVs0XRA5nFMdKvBdBZjgmUUqptlbs74OgvE2upms/edit#gid=1234"),"https://docs.google.com/spreadsheets/d/1BxiMVs0XRA5nFMdKvBdBZjgmUUqptlbs74OgvE2upms#gid=1234","with an account and another sheet");
foreach(string no in new[]{"docs.google.com/spreadsheets/u/0/","docs.google.com/document/d/1BxiMVs0XRA5nFMdKvBdBZjgmUUqptlbs74OgvE2upms/edit","evil.com/docs.google.com/spreadsheets/d/1BxiMVs0XRA5nFMdKvBdBZjgmUUqptlbs74OgvE2upms/edit","https://docs.google.com.evil.com/spreadsheets/d/1BxiMVs0XRA5nFMdKvBdBZjgmUUqptlbs74OgvE2upms/edit"})Same(GoogleSheet.KeyOf(no),"","no sheet: "+no);
// Numbers as they look
foreach(var (text,dot,want) in new (string,char,double?)[]{("$1,250.50",'.',1250.5),("(30)",'.',-30),("20%",'.',.2),("1.250,50 €",',',1250.5),("-5",'.',-5),("EUR 12",'.',12),("1 250,5",',',1250.5),("12/31/2026",'.',null),("North",'.',null),("3 apples",'.',null),("1,5",'.',null),("",'.',null),("$",'.',null),("-$3.20",'.',-3.2),("1.2E+5",'.',120000)})Check(GoogleSheet.Number(text,dot)==want,$"number {text}: {GoogleSheet.Number(text,dot)}");

Fresh();var v=sheet.Open().Single();
Check(v.Region==Area.Parse("A1:C4") && v.Used==Area.Parse("A1:C4") && v.Active==Area.Parse("A2") && v.HasHeaders && string.Join(",",v.Headers)=="Item,Price,Shop","what is open: "+v);
// Reading
Check(Do("what is in B3").Contains("150"),"a cell");Check(Do("what is the sum of Price").Contains("182.5"),"sum: "+Do("what is the sum of Price"));Check(Do("what is the average of B2 to B4").Contains("60.83"),"average");Check(Do("what is the highest value in Price").Contains("150"),"highest");
Check(page.Did.All(d=>d=="Last"),"reading changes nothing: "+string.Join(",",page.Did));
// Writing, each with its undo
string said=Do("put 25 in B3");Same(page.Show(3,2),"25","a number: "+said);Check(said.Contains("already"),"asks before it replaces: "+said);Undone("a number");
said=Do("put 007 in E1");Same(page.Show(1,5),"007","a code keeps its zeros: "+said);Undone("a code");
said=Do("put hello world in E2");Same(page.Show(2,5),"hello world","words: "+said);Undone("words");
said=Do("put 20% in E2");Same(page.Show(2,5),"20%","percent: "+said);Undone("percent");
said=Do("put today's date in E2");Same(page.Show(2,5),DateTime.Today.ToString("yyyy-MM-dd"),"today: "+said);Undone("a date");
said=Do("put the sum of the Price column in B6");Same(page.In.GetValueOrDefault((6,2)),"=SUM(B2:B4)","a sum: "+said);Check(said.Contains("182.5"),"and what it shows: "+said);Undone("a sum");
said=Do("add a column called Tax with Price times 0.2");Check(page.Show(1,4)=="Tax" && page.Show(2,4)=="0.5" && page.Show(4,4)=="6","a column of formulas: "+said+" "+page.All());Undone("a column");
said=Do("add a row with Chair, 45, West");Check(page.Show(5,1)=="Chair" && page.Show(5,2)=="45","a row: "+said+" "+page.All());Undone("a row");
said=Do("clear B2 to B4");Check(page.Show(2,2)=="" && page.Show(4,2)=="" && page.Show(1,2)=="Price","clear: "+said);Undone("a clear");
page.In[(2,4)]="=B2*2";said=Do("fill D2 down");Check(page.Show(3,4)=="300" && page.Show(4,4)=="60","fill down: "+said);Same(Back(),"back","undo of fill");Check(page.Show(3,4)=="" && page.In[(2,4)]=="=B2*2","only what was filled is gone");
Same(Do("what is the formula in D2").Contains("=B2*2").ToString(),"True","a formula is read");
Fresh();said=Do("go to B4");Same(page.At,"B4","go to a cell: "+said);Check(Do("go to Z900") is var far && (far.Contains("isn’t on this sheet")),"a cell that isn't there: "+far);
// The first cell is a formula: undo brings the formula back, not its number.
Fresh();page.In[(6,2)]="=SUM(B2:B4)";said=Do("put 5 in B6");Check(said.Contains("the formula"),"it says that a formula is there: "+said);Same(Back(),"back","undo over a formula");Same(page.In[(6,2)],"=SUM(B2:B4)","the formula is back");
// Later work of the person stays
Fresh();Do("put 25 in B3");page.Person(3,2,"26");Same(Back(),"the cells changed since then","a later change in the same cell stays");Same(page.Show(3,2),"26","as they left it");
Fresh();Do("put 25 in B3");page.Person(8,1,"mine");Check(Back().StartsWith("something else was changed"),"a later change elsewhere stays: "+Back());Check(page.Show(8,1)=="mine" && page.Show(3,2)=="25","both are still there: "+page.All());
// Only allowed to look
// "Stop" while the row is being added: what is there already is named, and undo knows it.
Fresh();{
    var asked=DirectRequest.Read("add a row with Chair, 45, West",FrontApp.Excel,DateTime.Now)!;var step=new ExcelJobs(sheet,7).Prepare(asked.Sheets[0]);
    page.Going=_=>{if(page.Show(5,1)!="")page.Stopped=true;};
    var (report,stop)=step.Run!(()=>{if(page.Stopped)throw new OperationCanceledException();});changes=report.Changes;page.Going=null;page.Stopped=false;
    Check(stop!=null && report.Stopped && page.Show(5,1)=="Chair" && page.Show(5,2)=="" && report.Changes.Length==1 && report.Text.Contains("Chair"),"stop in the middle of a row: "+report.Text+" "+page.All());Undone("a row that was stopped");
}
Fresh();Do("put 25 in B3");page.OtherSheetLast=true;Check(Back().StartsWith("something else was changed"),"a later change on another sheet stays");Check(page.OtherSheetLast && !page.Away && page.Show(3,2)=="25","and it was put back: "+string.Join(",",page.Did));
Fresh();Do("clear B2 to B4");page.HideOnUndo=true;Check(Back().StartsWith("something else was changed") && page.Did[^1]=="Redo","an undo that brings hidden rows is put back");
Fresh();page.Percent=true;said=Do("put 25 in E2");Check(page.Raws(2,5)=="25%" && changes.Length==1,"a number in a percent cell: "+said);
Fresh();page.OnlyLook=true;said=Do("put 25 in B3");Check(said.Contains("only be allowed to look") && changes.Length==0,"read-only: "+said);Same(page.All(),start,"nothing changed");page.Person(9,1,"their own");said=Do("clear B2");Check(said.Contains("kept some") && page.Show(9,1)=="their own","a clear that is refused undoes nothing of the person's: "+said);
// Another way of writing numbers
Fresh("Item|Preis / Stift|2,5 / Tisch|1.150,00");page.Comma=true;string german=page.All();Check(Do("what is the sum of Preis").Contains("1152.5"),"decimal commas: "+Do("what is the sum of Preis"));said=Do("put 2.5 in B5");Check(said.Contains("another way"),"it notices: "+said);Same(page.All(),german,"and takes it back");Do("put 7 in B5");Same(page.Show(5,2),"7","a whole number is fine");
// Hidden rows, merged cells, odd content
Fresh();page.Hidden.Add(3);said=Do("put 5 in B6");Check(said.StartsWith("!") && said.Contains("hidden"),"hidden rows: "+said);Same(page.All(),start,"nothing changed");
Fresh();page.Merged=(Area.Parse("A6:B7")!.Value,true);said=Do("put 5 in A6");
Check(said.Contains("merged") || page.Show(6,1)=="5","merged cells: "+said);said=Do("clear A6 to B7");Check(!page.Did.Contains("Delete"),"merged cells are left alone: "+said);
Fresh();page.In[(5,1)]="a <b>bold</b> & \"quoted\"\nline";v=sheet.Open()[0];Same(sheet.Texts(v,Area.Parse("A5:B5")!.Value)[0][0],"a <b>bold</b> & \"quoted\"\nline","text that looks like code, in two lines");
Fresh();Do("put say \"hi\" now in E1");Check(page.Show(1,5).Contains("\"hi\"") || page.Show(1,5).Contains("hi"),"quotes: "+page.Show(1,5));
// Other parts of the app do these
foreach(string other in new[]{"sort by Price","show only rows where Shop is North","make this a table"}){Fresh();Same(Do(other),"not mine",other);Check(page.Did.Count==0,"nothing touched: "+other);}
Check(Do("save this workbook").Contains("saves every change"),"saving: "+Do("save this workbook"));
// Another page in front
Fresh();Do("put 25 in B3");page.Key="https://docs.google.com/spreadsheets/d/bbbbbbbbbbbbbbbbbbbbbbbb#gid=0";Same(Back(),"that workbook isn’t open","undo only in the same sheet");Same(page.Show(3,2),"25","the other one is left alone");
Fresh();page.Rows=60000;Check(Do("what is in B3").Contains("too large"),"a huge sheet: "+Do("what is in B3"));
Console.WriteLine($"{passed} checks passed, {failed} failed.");return failed==0?0:1;
