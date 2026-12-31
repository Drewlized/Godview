using System.Diagnostics;
using System.IO;
using System.IO.Compression;

// "Make a table from the receipts in my downloads" and "add up ...", with real PDFs and pictures that were made for this: a
// bill, a scanned receipt, a photo of a till receipt and a bill of five pages whose total stands on the last one. The AI only
// says who a paper is from. Every date and amount has to be read by Windows' own readers.
static partial class Program{
    static void Bills(){
        UsualFolders();string down=Path.Combine(Environment.GetEnvironmentVariable("USERPROFILE")!,"Downloads"),table=Path.Combine(down,"Receipts table.xlsx");
        foreach(string f in Directory.GetFiles(down))if(Path.GetFileName(f)!="desktop.ini")File.Delete(f);
        foreach(string part in new[]{"inside","papers"})foreach(string f in Directory.GetFiles(Path.Combine(AppContext.BaseDirectory,part)))File.Copy(f,Path.Combine(down,Path.GetFileName(f)),true);
        File.WriteAllText(Path.Combine(down,"broken.pdf"),"%PDF-1.7 broken");
        string Names()=>string.Join(" | ",Directory.GetFiles(down).Select(f=>Path.GetFileName(f)!).Where(f=>f!="desktop.ini").Order(StringComparer.Ordinal));
        reply=(rules,words)=>{
            if(rules.Contains("Answer with one word from this list"))return words.Contains("Invoice")?"invoice":words.Contains("Receipt") || words.Contains("BAKERY")?"receipt":words.Contains("Agreement")?"contract":"none";
            if(rules.Contains("Say who sent it"))return words.Contains("Brightwater")?"Brightwater Energy":words.Contains("Hank")?"Hardware Hank":words.Contains("BAKERY")?"Corner Bakery":words.Contains("Moss")?"Moss and Fern Gardens":"Somebody Else";
            return "none";};
        WithMind();string before=Names();Say("  before: "+before);
        var clock=Stopwatch.StartNew();Ask("add up the receipts in my downloads");string said=Said("come to",120000);Say($"  added up after {clock.ElapsedMilliseconds} ms");
        Check(said.Contains("4 papers come to") && Names()==before,"it adds up and saves nothing: “"+said+"”");if(!said.Contains("come to"))Log("bills");
        Ask("make a table from the receipts in my downloads");said=Said("Here is the table",120000);Photo("table-asked");
        Check(said.Contains("Save it as") && Names()==before,"it shows the table and saves nothing yet: “"+said+"”");
        foreach(string row in new[]{"2026-11-03, Brightwater Energy: ","2026-03-15, Hardware Hank: ","2026-06-21, Corner Bakery: $8.20","2026-09-14, Moss and Fern Gardens: €19,000.00"})Check(said.Contains(row),"a row for "+row);
        Check(said.Contains("73.30") && said.Contains("104.44"),"both amounts of the PDFs");
        Check(said.Contains("broken.pdf") && said.Contains("locked.pdf") && said.Contains("damaged or has a password"),"what can't be read is named");
        Check(!said.Contains("4111") && !said.Contains("Somebody"),"no card number and nobody made up");
        Ask("yes");string done=Said("Saved",20000);Check(File.Exists(table),"saved: “"+done+"”: "+Names());
        if(File.Exists(table)){using var zip=ZipFile.OpenRead(table);using var read=new StreamReader(zip.GetEntry("xl/worksheets/sheet1.xml")!.Open());string sheet=read.ReadToEnd();
            Check(new[]{"<v>73.30</v>","<v>104.44</v>","<v>8.20</v>","<v>19000.00</v>"}.All(sheet.Contains) && !sheet.Contains("4111"),"the file has the four amounts and no card number");if(!sheet.Contains("19000"))Say("  "+sheet);}
        Ask("undo that");string back=Said("undid",9000);if(!back.Contains("undid")){Ask("yes");back=Said("undid",20000);}
        Check(Names()==before,"and it goes away again: “"+back+"”");if(Names()!=before)Log("undo table");
        reply=(_,_)=>"I don't know.";
    }
}
