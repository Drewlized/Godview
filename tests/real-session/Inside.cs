using System.Diagnostics;
using System.IO;

// "Rename the files in my downloads by what's in them" and "sort my downloads into folders", with real PDFs, a Word file and
// pictures that were made for this. Windows' own readers read them. The AI's words are made up here, and a name only counts
// when its words were really read, so a right name shows that the reading worked.
static partial class Program{
    static void Inside(){
        UsualFolders();string down=Path.Combine(Environment.GetEnvironmentVariable("USERPROFILE")!,"Downloads"),from=Path.Combine(AppContext.BaseDirectory,"inside"),kept=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Godview","undo-names.bin");
        foreach(string f in Directory.GetFiles(from))File.Copy(f,Path.Combine(down,Path.GetFileName(f)),true);
        File.Copy(Path.Combine(from,"scan0001.pdf"),Path.Combine(down,"scan0001 copy.pdf"),true);File.WriteAllText(Path.Combine(down,"broken.pdf"),"%PDF-1.7 broken");File.WriteAllText(Path.Combine(down,"tool.dat"),"x");
        string Names()=>string.Join(" | ",Directory.EnumerateFiles(down,"*",SearchOption.AllDirectories).Select(f=>Path.GetRelativePath(down,f)).Where(f=>f!="desktop.ini").Order(StringComparer.Ordinal));
        long Bytes()=>Directory.EnumerateFiles(down,"*",SearchOption.AllDirectories).Sum(f=>new FileInfo(f).Length);
        reply=(rules,words)=>{
            if(rules.Contains("Answer with one word from this list"))return words.Contains("Invoice")?"invoice":words.Contains("Receipt")?"receipt":words.Contains("Agreement")?"contract":words.Contains("What kind of picture")?"screenshot":"none";
            if(words.Contains("What does it show?"))return "Weather in Tromso";
            if(words.Contains("Describe in one or two"))return "Soft colors from blue to purple.";
            return words.Contains("Brightwater")?"Invoice Brightwater Energy":words.Contains("Hank")?"Receipt Hardware Hank":words.Contains("Rental")?"Rental Agreement Lena Moor":"none";};
        WithMind();string before=Names();long size=Bytes();Say("  before: "+before);
        var clock=Stopwatch.StartNew();Ask("rename the files in my downloads by what's in them");string said=Said("new name",90000);Say($"  asked after {clock.ElapsedMilliseconds} ms for 9 files");Photo("inside-asked");
        Check(said.Contains("new names") && Names()==before,"it shows the new names and changes nothing yet: “"+said+"”");if(!said.Contains("new names"))Log("no names");
        foreach(var (old,now) in new[]{("scan0001.pdf","Invoice Brightwater Energy 2026-11-03"),("scan0002.pdf","Receipt Hardware Hank 2026-03-15"),("doc1.docx","Rental Agreement Lena Moor 2026-05-01.docx"),("IMG_1.png","Weather in Tromso.png")})
            Check(said.Contains($"“{old}” → “{now}"),$"{old} gets “{now}”");
        Check(said.Contains("“scan0001 copy.pdf”") && said.Contains("(2).pdf”"),"the same paper twice gets a number");
        Check(!said.Contains("“IMG_2.png” →") && said.Contains("isn’t clear"),"a picture of nothing keeps its name");
        Check(!said.Contains("“broken.pdf” →") && !said.Contains("“locked.pdf” →") && said.Contains("damaged or has a password"),"a broken and a locked PDF keep theirs, and it says so");
        Ask("yes");string done=Said("Renamed",20000);string after=Names();Check(done.Contains("Renamed 5") && Bytes()==size,"after “yes”: “"+done+"”");Say("  after: "+after);Photo("inside-done");
        Check(File.Exists(kept) && !Holds(kept,"scan0001") && !Holds(kept,"Brightwater"),"the old names are kept, encrypted");
        Quit();Start();Thread.Sleep(1500);
        Ask("undo the job");string back=Said("undid",20000);if(!back.Contains("undid") && back.Contains("?")){Ask("yes");back=Said("undid",20000);}
        Check(Names()==before && Bytes()==size,"after GODVIEW was closed and opened again, all old names come back: “"+back+"”");if(Names()!=before){Say("  now: "+Names());Log("undo");}
        Check(!File.Exists(kept),"and the kept list is gone");

        Ask("sort my downloads into folders by what's in them");said=Said("like this",90000);Check(said.Contains("“Invoices”, new") && Names()==before,"it shows the folders first: “"+said+"”");Photo("sorted-asked");
        Ask("yes");done=Said("Sorted",20000);Check(File.Exists(Path.Combine(down,"Invoices","scan0001.pdf")) && File.Exists(Path.Combine(down,"Receipts","scan0002.pdf")) && File.Exists(Path.Combine(down,"Contracts","doc1.docx")) && File.Exists(Path.Combine(down,"broken.pdf")),"sorted: “"+done+"”: "+Names());
        Ask("undo that");back=Said("undid",9000);if(!back.Contains("undid")){Ask("yes");back=Said("undid",20000);}
        Check(Names()==before && !Directory.Exists(Path.Combine(down,"Invoices")) && Bytes()==size,"and back again: “"+back+"”");
        // The ordinary jobs still mean what they meant.
        Ask("rename broken.pdf in my downloads to Old plan");Said("Renamed",9000);Check(File.Exists(Path.Combine(down,"Old plan.pdf")),"an ordinary new name still works: “"+Words("Answer")+"”");
        reply=(_,_)=>"I don't know.";
    }
    // "Click list and then map" with buttons called "List view" and "Map view": one short question to the AI for each name.
    static void LongerNames(){
        Environment.SetEnvironmentVariable("ORBIT_DIRECT_PRESSES","1");int kinds=0;string kind="name";
        reply=(rules,_)=>{if(!rules.Contains("Answer name or headline"))return "{\"action\":\"done\",\"value\":\"\"}";Interlocked.Increment(ref kinds);return kind;};
        WithMind();
        for(int i=0;i<3;i++){
            garden.Invoke(()=>garden.Clear());kinds=0;var c=Stopwatch.StartNew();Ask("click list and then click map");
            bool ok=Until(()=>garden.Heard=="List view;Map view;",9000);long took=c.ElapsedMilliseconds;Thread.Sleep(1500);
            Check(ok && garden.Heard=="List view;Map view;",$"both are pressed once, in order, after {took} ms: {garden.Heard} The AI was asked {kinds} times. It says “{Words("Answer")}”");
            Check(kinds==(i==0?2:0),"each name is asked about once, and the answers are kept for the same words: "+kinds);if(!ok)Log("names");
        }
        Thread.Sleep(10500);kind="headline";garden.Invoke(()=>garden.Clear());kinds=0;Ask("click list and then click map");Thread.Sleep(7000);
        Check(garden.Heard=="" && kinds==1,$"a headline isn't pressed this way: “{garden.Heard}”, asked {kinds} times. It says “{Words("Answer")}”");
        Environment.SetEnvironmentVariable("ORBIT_DIRECT_PRESSES",null);reply=(_,_)=>"I don't know.";Quit();Start();
    }
}
