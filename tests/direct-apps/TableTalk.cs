using System.IO.Compression;
using System.Text;
using DrewOrbit;

/// <summary>"Make a table from these receipts" and "add up these receipts", through the shipped turn.</summary>
static class TableTalk
{
    internal static async Task Run(Action<bool,string> check,Func<(Popup,FakeExplorer,string)> folder)
    {
        var now=new DateTime(2026,12,31,12,0,0);
        foreach(var (say,verb,which) in new[]{
            ("make a table from these receipts",FileVerb.TableInside,"selected"),("make me a spreadsheet from these invoices",FileVerb.TableInside,"selected"),("put these receipts into a table",FileVerb.TableInside,"selected"),
            ("turn these invoices into a spreadsheet with date, shop and total",FileVerb.TableInside,"selected"),("put the receipts in my downloads into a spreadsheet",FileVerb.TableInside,"downloads"),("create a table of all the invoices in this folder",FileVerb.TableInside,"all"),
            ("please make an excel sheet from these bills",FileVerb.TableInside,"selected"),("make a table with the dates and totals from these PDFs",FileVerb.TableInside,"selected"),("extract the totals from these invoices",FileVerb.TableInside,"selected"),
            ("put the date and total of these papers in a table",FileVerb.TableInside,"selected"),("make a table from these papers",FileVerb.TableInside,"selected"),("list these receipts in a spreadsheet",FileVerb.TableInside,"selected"),("make a table from my receipts",FileVerb.TableInside,"all"),
            ("make a list of the totals of these receipts",FileVerb.TableInside,"selected"),("put these files in a table with the total of each",FileVerb.TableInside,"selected"),("make a spreadsheet from the PDFs in my downloads with date and amount",FileVerb.TableInside,"downloads"),
            ("add up these receipts",FileVerb.SumInside,"selected"),("add these receipts up",FileVerb.SumInside,"selected"),("what do these invoices come to",FileVerb.SumInside,"selected"),("how much did I spend on these receipts",FileVerb.SumInside,"selected"),
            ("what's the total of these bills",FileVerb.SumInside,"selected"),("sum up the invoices in my downloads",FileVerb.SumInside,"downloads"),("total these receipts",FileVerb.SumInside,"selected"),("how much are these bills altogether",FileVerb.SumInside,"")}){
            var job=ExplorerRequest.Read(say,FrontApp.Explorer,now);
            if(which==""){check(job?.Verb is null or FileVerb.SumInside,"\""+say+"\"");continue;}
            check(job?.Verb==verb && (job.Items!.Which==which || job.Items.Place==which),$"\"{say}\": {job?.Verb} {job?.Items}");
        }
        foreach(string say in new[]{"make a table","make a table of these files","make a list of these files","make a table from this page","put this in a table","make a table from these cells","add up these numbers","add up column B","sum these up","what's the total","what do these files add up to",
            "add up my receipts from last month","add up the groceries on these receipts","how much did I spend on groceries","don't make a table from these receipts","make a table from these receipts tomorrow","if I ask, add up these receipts","open the receipts in my downloads","delete these receipts","make a table for my birthday","make a list of things to buy","put these receipts in a folder"})
            check(ExplorerRequest.Read(say,FrontApp.Explorer,now)?.Verb is not (FileVerb.TableInside or FileVerb.SumInside),"left to others: "+say);
        check(ExplorerRequest.Read("make a table from these receipts",FrontApp.Browser,now)==null && ExplorerRequest.Read("add up the receipts in my downloads",FrontApp.Browser,now)?.Verb==FileVerb.SumInside,"\"these\" only with files in front, a named place from anywhere");
        check(ExplorerRequest.Read("make a table from these receipts with date, tax and total",FrontApp.Explorer,now)?.Names is ["tax"] && ExplorerRequest.Read("make a table from these receipts with the shop name, date and amount",FrontApp.Explorer,now)?.Names is [],"what can't be filled in is known");

        // ---- amounts, as they are written
        foreach(var (line,want) in new[]{("Total 104.44","104.44"),("Total $1,204.55","$1,204.55"),("Summe 1.204,55 €","€1,204.55"),("TOTAL 8,20 EUR","€8.20"),("Total 1 204,55 kr","1,204.55 kr|204.55 kr"),("Total 2 104.44","2,104.44|104.44"),("Total 1\u00a0204,55 kr","1,204.55 kr"),("Total: 1'204.50 CHF","1,204.50 CHF"),("Total ¥1,200","¥1,200.00"),("Total -12.00","−12.00"),("Total $5","$5.00"),("Total 3 items 45.20","45.20"),
            ("Total 100.00 19.00 119.00","119.00"),("Total 12",""),("Total 19%",""),("Total 12:30",""),("Subtotal 96.48",""),("Total tax 7.96",""),("You saved total 3.00",""),("Total savings 3.00",""),("Total 1.204 €","€1,204.00"),("Total 12.05.2026",""),("Amount due USD 73.30","$73.30"),("Total 4111 1111 1111 1111","")})
            check(string.Join("|",InsidePaper.Totals([line]).Select(s=>InsidePaper.Show(s.Value,s.Currency)))==want,$"total in \"{line}\": \"{string.Join("|",InsidePaper.Totals([line]).Select(s=>InsidePaper.Show(s.Value,s.Currency)))}\"");
        check(InsidePaper.Totals(["Subtotal 96.48","Tax 7.96","Total 104.44","Cash 110.00","Change 5.56"]) is [{Value:104.44m}],"a receipt");
        check(InsidePaper.Totals(["Total 73.30","Paid 73.30","Balance due 0.00"]) is [{Value:73.30m}],"a paid invoice");
        check(InsidePaper.Totals(["TOTAL","8.20","CARD 8.20"]) is [{Value:8.20m}],"the number stands under the word");
        check(InsidePaper.Totals(["Total 50.00","Total 60.00"]).Length==2,"two totals are a doubt");
        check(InsidePaper.Totals(["Total 64.00","Previous balance 20.00","Total due 84.00"]) is [{Value:84m}],"the surer word wins");

        Popup p=null!;FakeExplorer pc=null!;string root="",down="",pay="none",cost="none",kind="receipt";
        void Fresh(){UndoLog.Clear();(p,pc,root)=folder();down=Path.Combine(root,"Downloads");foreach(string f in Directory.GetFiles(down))File.Delete(f);FakeBrain.Asked.Clear();FakeBrain.Gone=false;pay=cost="none";
            FakeBrain.Answer=(rules,q,_,_)=>rules==InsidePaper.PayRules?pay:rules==InsidePaper.CostRules?cost:rules==InsideKinds.PaperRules?q.Contains("Cake")?"recipe":kind:
                q.Contains("Harbor")?"Harbor Energy":q.Contains("Hank")?"Hardware Hank":q.Contains("Pixel")?"Pixel & Pine 4111 1111 1111 1111":"Made Up Ltd";}
        void Put(string name,string text)=>File.WriteAllText(Path.Combine(down,name),text);
        void Select()=>pc.Windows[0]=pc.Windows[0] with{Selected=Directory.GetFiles(down).Order(StringComparer.Ordinal).ToArray()};
        string[] Tables()=>Directory.GetFiles(down,"*.xlsx").Select(f=>Path.GetFileName(f)!).Order(StringComparer.Ordinal).ToArray();
        string Sheet(string name){using var z=ZipFile.OpenRead(Path.Combine(down,name));using var r=new StreamReader(z.GetEntry("xl/worksheets/sheet1.xml")!.Open());return r.ReadToEnd();}
        const string bill="Harbor Energy\nInvoice\nInvoice date 3 November 2026\nTotal due $73.30",hank="Hardware Hank\nReceipt\nMar 15, 2026\nSubtotal 96.48\nTax 7.96\nTotal $104.44\nVISA 4111 1111 1111 1111 PIN 4821",pixel="Pixel & Pine Studio\nInvoice\nDate 19.08.2026\nLogo 450,00\nBetrag 450,00 EUR\nCard 4111 1111 1111 1111";

        Fresh();Put("a.txt",bill);Put("b.txt",hank);Put("c.txt",pixel);Put("d.txt","");Put("e.exe","MZ");Put("f.txt","Corner cafe\nCoffee 3.20\nCake 4.00");Select();int files=Directory.GetFiles(down).Length;
        await p.Say("Make a table from these receipts.");
        check(p.Asking && Tables().Length==0,"asks first and saves nothing: "+p.Said);
        check(p.Said.Contains("2026-03-15, Hardware Hank: $104.44") && p.Said.Contains("2026-11-03, Harbor Energy: $73.30") && p.Said.Contains("2026-08-19, Pixel & Pine: €450.00"),"shows every row: "+p.Said);
        check(p.Said.Contains("Together: $177.74 and €450.00"),"two currencies are never added up");
        check(p.Said.Contains("“d.txt” (it is empty)") && p.Said.Contains("“e.exe” (I can’t look into .exe files)") && p.Said.Contains("“f.txt” (the total isn’t clear)"),"names what is missing: "+p.Said);
        check(!p.Said.Contains("4111") && !p.Said.Contains("4821") && !p.Said.Contains("Made Up"),"no card number, no PIN and nothing invented");
        check(p.Private,"what was in the papers stays out of the next request");
        await p.Say("No.");check(Tables().Length==0,"no saves nothing");
        await p.Say("Make a table from these receipts.");await p.Say("Yes.");
        check(Tables() is ["Receipts table.xlsx"] && Directory.GetFiles(down).Length==files+1,"yes saves one new file: "+p.Said);
        string sheet=Sheet("Receipts table.xlsx");
        check(sheet.Contains("<v>104.44</v>") && sheet.Contains("<v>177.74</v>") && sheet.Contains("SUMIF(") && !sheet.Contains("4111") && !sheet.Contains("4821") && !sheet.Contains("Made Up") && sheet.Contains("the total isn’t clear"),"the file holds the numbers, the sums and the doubts, and nothing private");
        Select();
        await p.Say("Undo that.");if(p.Asking2)await p.Say("Yes.");check(Tables().Length==0 && Directory.GetFiles(down).Length==files,"undo takes the table away and nothing else: "+p.Said);

        // Never over another one.
        Fresh();Put("a.txt",bill);Put("Invoices table.xlsx","my own");pc.Windows[0]=pc.Windows[0] with{Selected=[Path.Combine(down,"a.txt")]};
        await p.Say("Put these invoices in a spreadsheet.");Put("Invoices table (2).xlsx","just now");await p.Say("Yes.");
        check(File.ReadAllText(Path.Combine(down,"Invoices table.xlsx"))=="my own" && File.ReadAllText(Path.Combine(down,"Invoices table (2).xlsx"))=="just now" && File.Exists(Path.Combine(down,"Invoices table (3).xlsx")),"nothing is replaced, also when a name is taken after the question: "+p.Said);
        // Words from a paper are no formulas.
        Fresh();Put("a.txt","=HYPERLINK Harbor\nTotal $5.00");Select();FakeBrain.Answer=(_,_,_,_)=>"=HYPERLINK";await p.Say("Make a table from these papers.");await p.Say("Yes.");
        check(Tables() is ["Papers table.xlsx"] && Sheet("Papers table.xlsx") is var s && s.Split("<f>").Length==2 && s.Contains("SUM(C2:C2)"),"only the sum is a formula: "+p.Said);

        // The model may only point at a number, and has to do it twice.
        const string two="Harbor Energy\nTotal 50.00\nTotal 60.00";
        foreach(var (one,other,want) in new[]{("60.00","60.00","60.00"),("60.00","50.00","no total"),("60.00","none","no total"),("none","60.00","no total"),("99.00","99.00","no total")}){
            Fresh();Put("a.txt",two);Select();pay=one;cost=other;await p.Say("Make a table from these bills.");check(p.Asking && p.Said.Contains("Harbor Energy: "+want),$"\"{one}\" and \"{other}\" give {want}: "+p.Said);
        }
        // ---- only adding up
        Fresh();Put("a.txt",bill);Put("b.txt",hank);Put("c.txt",hank);Put("d.txt","fog fog fog");Select();await p.Say("Add up these receipts.");
        check(!p.Asking && p.Said.StartsWith("3 papers come to $282.18.") && p.Said.Contains("“c.txt” looks the same as another one, and is counted too") && p.Said.Contains("“d.txt” (I see no total in it)") && Directory.GetFiles(down).Length==4,"adds up, says what is missing or double, and saves nothing: "+p.Said);
        Fresh();Put("a.txt","fog fog fog");Select();await p.Say("Add up these receipts.");check(p.Said.StartsWith("I couldn’t read a clear total in it."),"no number from nothing: "+p.Said);
        Fresh();Put("a.txt","Harbor Energy\nCredit note 551\nTotal $20.00");Put("b.txt",bill);Select();await p.Say("Add up these invoices.");check(p.Said.StartsWith("2 papers come to $53.30."),"money back is taken off: "+p.Said);
        // A whole folder also holds other things.
        Fresh();Put("a.txt",bill);Put("cake.txt","Lemon Cake\nCosts about $5.00 to make");Put("notes.txt","call the plumber");Put("game.exe","MZ");await p.Say("Make a table from the receipts in my downloads.");
        check(p.Asking && p.Said.Contains("Harbor Energy") && p.Said.Contains("I left out 2 files that are no receipt or invoice") && !p.Said.Contains("cake"),"others are left out: "+p.Said);
        Fresh();Put("a.txt",bill);Select();await p.Say("Make a table from these receipts with date, tax and total.");check(p.Said.Contains("not: tax"),"a wish that can't be filled in is said: "+p.Said);
        Fresh();Put("a.txt",bill);Select();FakeBrain.Gone=true;await p.Say("Make a table from these receipts.");check(!p.Asking && p.Said.StartsWith("The AI on this PC didn’t answer"),"without the AI nothing happens: "+p.Said);
        // Rows of a Word table stay together.
        string doc=Path.Combine(down,"w.docx");using(var z=ZipFile.Open(doc,ZipArchiveMode.Create))using(var w=new StreamWriter(z.CreateEntry("word/document.xml").Open()))w.Write("<d><tbl><tr><tc><p><t>Total</t></p></tc><tc><p><t>2</t></p></tc><tc><p><t>104.44</t></p></tc></tr></tbl><p><t>Thanks</t></p></d>");
        check(InsidePaper.Totals(InsideNaming.Plain(InsideDocument.Read(doc,true).Words).Split(" / ")).Any(s=>s.Value==104.44m),"a Word table: "+InsideDocument.Read(doc,true).Words);
        Put("w.html","<table><tr><td>Tea</td><td>4.00</td></tr><tr><td><b>Total</b></td><td>2</td><td>8.00</td></tr></table>");
        check(InsidePaper.Totals(InsideNaming.Plain(InsideDocument.Read(Path.Combine(down,"w.html"),true).Words).Split(" / ")) is [{Value:8m}],"a table on a page: "+InsideDocument.Read(Path.Combine(down,"w.html"),true).Words);
        Fresh();

        // For the other programs: every kind of row, written once and opened by tests/inside-files/open.sh.
        if(Environment.GetEnvironmentVariable("TABLE_OUT") is {Length:>0} to){File.Delete(to);InsideSheet.Write(to,[new("2026-03-15","Hardware <Hank> & \"Söhne\"",104.44m,"$","a b.pdf",""),new("04-03-2026","=1+1",8.2m,"","c.png",""),new("","",null,"","d.pdf","the total isn’t clear"),new("2026-11-03","Pixel",-450m,"€","e.pdf","money back"),new("2026-11-04","Pixel",1450.5m,"€","f.pdf","")]);}
    }
}
