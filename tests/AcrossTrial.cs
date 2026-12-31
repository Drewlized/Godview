using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace DrewOrbit;

// One sentence across programs, through the shipped Popup: the real File Explorer, the real LibreOffice, real files.
// Only the sheet is a stand-in.
public partial class Popup
{
    async Task AcrossPart(Action<bool,string> Is,Action<string> note,Func<string,Task> turn,Action fresh,Func<string[],Task> pick,Func<string,string> at,List<JobReport> reports)
    {
        bool was=Office.On;Office.On=true;var realSheets=sheets;IntPtr folderWindow=ExplorerProbe.Window;
        var sheet=new FakeSheets();sheets=sheet;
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
        }
        finally{
            Office.On=was;sheets=realSheets;
            // Only what the trial made itself.
            string left=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),"GodviewTrial.pdf");if(File.Exists(left))File.Delete(left);
            if(ExplorerProbe.Window!=folderWindow)await DirectTurns.Sta(()=>{foreach(object one in LibreOffice.Each((object)LibreOffice.Desk().getComponents()).ToArray()){((dynamic)one).setModified(false);((dynamic)one).close(true);}return 0;});
            ExplorerProbe.Window=folderWindow;
        }
    }
}
