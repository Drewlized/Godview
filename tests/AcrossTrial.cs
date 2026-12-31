using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace DrewOrbit;

// One sentence across programs, through the shipped Popup: the real File Explorer, the real LibreOffice, real files.
// The sheet is a stand-in at first, and real LibreOffice Calc after that.
public partial class Popup
{
    async Task AcrossPart(Action<bool,string> Is,Action<string> note,Func<string,Task> turn,Action fresh,Func<string[],Task> pick,Func<string,string> at,List<JobReport> reports)
    {
        // As on a PC with LibreOffice and without Microsoft's programs.
        bool was=Office.Libre;Is(was && !Office.Microsoft,"LibreOffice is on by itself, Microsoft's programs are not");Office.Libre=true;var realSheets=sheetsFor;IntPtr folderWindow=ExplorerProbe.Window;
        var sheet=new FakeSheets();sheetsFor=_=>sheet;
        try{
            // Names from the sheet, on real files in the order that File Explorer shows.
            foreach(string n in new[]{"p1.jpg","p2.jpg","p3.jpg"})File.WriteAllText(at(n),n);
            await Task.Delay(1500);
            sheet.Fill("Name","Beach","Dinner","Boat");
            fresh();await pick(["p1.jpg","p2.jpg","p3.jpg"]);await turn("Rename these files from the names in this sheet.");
            Is(Answer.Text.EndsWith('?') && File.Exists(at("p1.jpg")) && !File.Exists(at("Beach.jpg")),"names from a sheet: asks first: "+Answer.Text);
            await turn("Yes.");Is(new[]{"Beach","Dinner","Boat"}.Select((n,i)=>File.Exists(at(n+".jpg")) && File.ReadAllText(at(n+".jpg"))=="p"+(i+1)+".jpg").All(x=>x),"names from a sheet: renamed in order: "+Answer.Text);
            await turn("Undo the job.");if(!File.Exists(at("p1.jpg")))await turn("Yes.");Is(new[]{"p1.jpg","p2.jpg","p3.jpg"}.All(n=>File.Exists(at(n))),"names from a sheet: undo: "+Answer.Text);

            if(!LibreOffice.Installed){note("NOTE LibreOffice is not installed, so the rest was left out");return;}
            string desktop=Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),pdf=Path.Combine(desktop,"GodviewTrial.pdf");
            if(File.Exists(pdf))throw new InvalidOperationException("GodviewTrial.pdf is already on the desktop. The trial leaves it alone.");
            string name=await DirectTurns.Sta(()=>new WriterApp().New());WordView? letter=null;
            for(int i=0;i<80 && letter is not {Window:not 0};i++){await Task.Delay(250);try{letter=(await DirectTurns.Sta(()=>new WriterApp().Open())).FirstOrDefault(v=>v.Name==name);}catch(InvalidOperationException){}}
            Is(letter is {Window:not 0},"Writer: its window is found");
            if(letter is not {Window:not 0})return;
            ExplorerProbe.Window=letter.Window;
            Is(DirectFront(letter.Window)==FrontApp.Word,"Writer: seen as the document in front: "+Desktop.AppOf(letter.Window)+" · "+Desktop.Name(letter.Window));
            async Task<string> Text()=>await DirectTurns.Sta(()=>{var app=new WriterApp();return app.Look(app.Open().First(v=>v.Name==name)).Text;});
            string before=await Text();
            sheet.At.Clear();sheet.Fill("Item|Price","Pen|2","Desk|150");
            fresh();await turn("Put this Excel table in my Word document.");string with=await Text();
            Is(with.Contains("Item\aPrice\a\aPen\a2\a\aDesk\a150\a\a"),"Writer: the table is in the document: "+Answer.Text);
            await turn("Undo that.");Is(await Text()==before,"Writer: undo takes it out: "+Answer.Text);

            fresh();await turn("Save it as a PDF called GodviewTrial on my desktop and open the folder.");
            Is(File.Exists(pdf) && File.ReadAllText(pdf).StartsWith("%PDF"),"PDF on the desktop: "+Answer.Text);
            var shown=(await DirectTurns.Sta(()=>new ExplorerShell().Views())).Select(v=>v.Folder).ToArray();
            Is(shown.Contains(desktop,StringComparer.OrdinalIgnoreCase),"its folder is open: "+string.Join(" · ",shown));
            byte[] first=File.Exists(pdf)?File.ReadAllBytes(pdf):[];
            fresh();await turn("Save it as a PDF called GodviewTrial on my desktop.");Is(Answer.Text.EndsWith("back.") && Answer.Text.Contains('?') && File.ReadAllBytes(pdf).SequenceEqual(first),"PDF: the second time it asks: "+Answer.Text);
            await turn("No.");Is(File.ReadAllBytes(pdf).SequenceEqual(first),"PDF: no leaves it");
            File.Delete(pdf);
            fresh();await turn("Put this table from Excel in my Word document, save it as a PDF called GodviewTrial on my desktop and open the folder.");
            Is(File.Exists(pdf) && (await Text()).Contains("Desk\a150"),"three parts: "+Answer.Text);
            await turn("Undo that.");await turn("Yes.");Is(!File.Exists(pdf) && await Text()==before,"three parts: one undo for all: "+Answer.Text);

            // From here on the sheet is real too.
            sheetsFor=realSheets;SheetView? open=null;string book=await DirectTurns.Sta(()=>new CalcApp().New());
            for(int i=0;i<80 && open==null;i++){await Task.Delay(250);try{open=(await DirectTurns.Sta(()=>new CalcApp().Open())).FirstOrDefault(v=>v.Book==book);}catch(InvalidOperationException){}}
            Is(open!=null,"Calc: its window is found: "+string.Join(" · ",Desktop.WindowsOf("soffice.bin").Select(Desktop.Name)));
            if(open==null)return;
            ExplorerProbe.Window=open.Window;Is(DirectFront(open.Window)==FrontApp.Excel,"Calc: seen as the sheet in front");
            await DirectTurns.Sta(()=>{var app=new CalcApp();app.PutBack(open,Area.Parse("A1:B4")!.Value,[["Item","Price"],["Pen","2"],["Desk","150"],["Lamp","30"]]);app.Go(open,Area.Parse("A2")!.Value);return 0;});
            async Task<string> Sheet()=>await DirectTurns.Sta(()=>{var app=new CalcApp();var v=app.Open().First(x=>x.Window==open.Window);return string.Join("/",app.Texts(v,v.Used).Select(r=>string.Join("|",r)));});
            string plain=await Sheet();Is(plain=="Item|Price/Pen|2/Desk|150/Lamp|30","Calc: filled: "+plain);
            fresh();await turn("Sort by Price highest first.");Is(await Sheet()=="Item|Price/Desk|150/Lamp|30/Pen|2","Calc: sorted: "+Answer.Text);await turn("Undo that.");Is(await Sheet()==plain,"Calc: undo of the order: "+Answer.Text);
            fresh();await turn("Put the sum of the Price column in B6.");Is((await Sheet()).EndsWith("182"),"Calc: a sum: "+Answer.Text);await turn("Undo that.");Is(await Sheet()==plain,"Calc: undo of the sum: "+Answer.Text);
            fresh();await turn("Put 25 in B3.");Is(await Sheet()==plain && Answer.Text.EndsWith('?'),"Calc: asks before it replaces: "+Answer.Text);await turn("Yes.");Is((await Sheet()).Contains("Desk|25"),"Calc: yes: "+Answer.Text);await turn("Undo that.");Is(await Sheet()==plain,"Calc: undo of it: "+Answer.Text);
            fresh();await turn("What is the average of the Price column?");Is(Answer.Text.Contains("60"),"Calc: an average: "+Answer.Text);
            fresh();await turn("Put this table in my Word document, save it as a PDF called GodviewTrial on my desktop and open the folder.");
            Is((await Text()).Contains("Item\aPrice\a\aPen\a2\a\aDesk\a150\a\aLamp\a30\a\a") && (File.Exists(pdf) || File.Exists(Path.Combine(desktop,"GodviewTrial.pdf"))),"Calc: into Writer, a PDF and its folder: "+Answer.Text);
            await turn("Undo that.");await turn("Yes.");Is(!File.Exists(pdf) && await Text()==before,"Calc: one undo for all: "+Answer.Text);
            fresh();await turn("Make a slide called Prices from this table.");for(int i=0;i<2 && Answer.Text.EndsWith('?');i++)await turn("Yes.");
            DeckView? deck=null;for(int i=0;i<40 && deck is not {Window:not 0};i++){await Task.Delay(250);try{deck=(await DirectTurns.Sta(()=>new ImpressApp().Open())).FirstOrDefault();}catch(InvalidOperationException){}}
            Is(deck?.Slides.Any(s=>s.Title=="Prices")==true,"Calc: into Impress: "+Answer.Text);
            // The slide show, by voice.
            if(deck is {Window:not 0}){
                ExplorerProbe.Window=deck.Window;async Task<bool> Runs()=>await DirectTurns.Sta(()=>new ImpressApp().Open().FirstOrDefault()?.Show is not (null or 0));
                fresh();await turn("Start the slide show.");await Task.Delay(1500);Is(await Runs(),"Impress: the show runs: "+Answer.Text);
                fresh();await turn("End the slide show.");await Task.Delay(1500);Is(!await Runs(),"Impress: the show ends: "+Answer.Text);
            }
            // Names from a real sheet, for real files.
            await DirectTurns.Sta(()=>{var app=new CalcApp();app.PutBack(open,Area.Parse("A1:B4")!.Value,[["Name",""],["Beach",""],["Dinner",""],["Boat",""]]);app.Go(open,Area.Parse("A2")!.Value);return 0;});
            ExplorerProbe.Window=folderWindow;fresh();await pick(["p1.jpg","p2.jpg","p3.jpg"]);await turn("Rename these files from the names in this sheet.");await turn("Yes.");
            Is(new[]{"Beach","Dinner","Boat"}.All(n=>File.Exists(at(n+".jpg"))),"Calc: names for files: "+Answer.Text);await turn("Undo the job.");if(!File.Exists(at("p1.jpg")))await turn("Yes.");Is(File.Exists(at("p1.jpg")),"Calc: the old names are back: "+Answer.Text);
        }
        finally{
            Office.Libre=was;sheetsFor=realSheets;
            // Only what the trial made itself.
            string left=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),"GodviewTrial.pdf");if(File.Exists(left))File.Delete(left);
            if(LibreOffice.Installed && Desktop.WindowsOf("soffice.bin").Length>0)await DirectTurns.Sta(()=>{foreach(object one in LibreOffice.Each((object)LibreOffice.Desk().getComponents()).ToArray())try{((dynamic)one).setModified(false);((dynamic)one).close(true);}catch(System.Runtime.InteropServices.COMException){}return 0;});
            ExplorerProbe.Window=folderWindow;
        }
    }
}
