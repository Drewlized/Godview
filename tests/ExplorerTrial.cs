using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

internal static class ExplorerProbe
{
    internal static IntPtr Window;
    internal static bool Sound; // Another app is playing.
    internal static Process NoStart(object info)=>throw new InvalidOperationException("The trial never starts a program: "+info);
}

public partial class Popup
{
    [System.Runtime.InteropServices.DllImport("user32.dll",EntryPoint="PostMessageW")] static extern bool TrialClose(IntPtr h,uint message,nint a,nint b);
    async Task ExplorerFlow()
    {
        using var log=new StreamWriter("verification.txt"){AutoFlush=true};
        int failed=0,passed=0;
        void Is(bool ok,string name){log.WriteLine((ok?"PASS ":"FAIL ")+name+(ok?"":$" · answer «{Answer.Text}» caption «{PillText.Text}» mode {mode}"));if(ok)passed++;else failed++;}
        string root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),"GodviewTest-"+Guid.NewGuid().ToString("N")[..8]);
        string At(string name)=>Path.Combine(root,name);
        bool Here(params string[] names)=>names.All(n=>File.Exists(At(n)) || Directory.Exists(At(n)));
        string Tree()=>string.Join("|",Directory.EnumerateFileSystemEntries(root,"*",SearchOption.AllDirectories).Order(StringComparer.Ordinal).Select(p=>p+(File.Exists(p)?"="+File.ReadAllText(p):"")));
        var shell=new ExplorerShell();
        var reports=new List<JobReport>();
        DirectTurns.Finished+=reports.Add;
        CancellationTokenSource mic=new();
        async Task Idle(){
            long limit=Environment.TickCount64+20000;int quiet=0;
            while(quiet<3 && Environment.TickCount64<limit){await Task.Delay(15);quiet=session==null && pendingTurns.Count==0 && speakerPending==0?quiet+1:0;}
            if(quiet<3)log.WriteLine("NOTE a request was still open in mode "+mode);
        }
        void Say(string words){issuedAt=0;DeliverWords(StampDelivery(),words,true,[],mic.Token);}
        async Task Turn(string words){Say(words);await Idle();}
        async Task<bool> Until(Func<bool> done){for(int i=0;i<600 && !done();i++)await Task.Delay(20);return done();}
        void Fresh(bool automatic=true){
            StopSession();EndTurn();ResetTurns();ClearQueuedSpeech();ForgetWindowsTurn();
            mic.Cancel();mic=new();live=mic;previous=ExplorerProbe.Window;
            recent=lastLive=earlyDone=echo="";issuedAt=echoEnd=0;negativeUntil=0;pendingChoice=null;lastSpoken=null;standby=false;
            Navigate.IsChecked=automatic;reports.Clear();ExplorerProbe.Sound=false;
        }
        Task<ExplorerView[]> Views()=>DirectTurns.Sta(shell.Views);
        async Task<ExplorerView?> View()=>(await Views()).FirstOrDefault(v=>v.Folder.Equals(root,StringComparison.OrdinalIgnoreCase));
        // Selects like a person did it, and reads the selection back before anything is asked.
        async Task Pick(params string[] names){
            for(int attempt=0;attempt<20;attempt++){
                try{
                    var view=await View()??throw new InvalidOperationException("the folder is not open");
                    await DirectTurns.Sta(()=>{for(int i=0;i<names.Length;i++)shell.Mark(view,At(names[i]),true,i==0);return 0;});
                    var now=(await View())?.Selected??[];
                    if(now.Select(p=>Path.GetFileName(p)!).Order().SequenceEqual(names.Order(),StringComparer.OrdinalIgnoreCase))return;
                }catch(InvalidOperationException){}
                await Task.Delay(250);
            }
            throw new InvalidOperationException("File Explorer did not select "+string.Join(", ",names));
        }
        void Reply(){if(live==null || mic.IsCancellationRequested){mic=new();live=mic;}}
        try{
            if(Environment.GetEnvironmentVariable("GODVIEW_TRIAL")=="sheet"){await SheetPart(Is,x=>log.WriteLine("NOTE "+x),Turn,()=>Fresh());return;}
            Directory.CreateDirectory(root);
            foreach(string n in new[]{"one.txt","two.txt","keep.txt","report.pdf"})File.WriteAllText(At(n),n);
            Directory.CreateDirectory(At("Old/deep"));File.WriteAllText(At("Old/deep/inside.txt"),"inside");
            using(Process.Start(new ProcessStartInfo("explorer.exe","\""+root+"\""){UseShellExecute=false})){}
            ExplorerView? open=null;
            for(int i=0;i<120 && open==null;i++){await Task.Delay(250);try{open=await View();}catch(InvalidOperationException){}}
            if(open==null)throw new InvalidOperationException("File Explorer did not open the test folder. Open folders: "+(await Views()).Length);
            ExplorerProbe.Window=open.Window;
            Is(Desktop.FolderWindow(open.Window) && Desktop.AppOf(open.Window)=="explorer","the test folder is open in File Explorer");
            string start=Tree();

            // A delete that nobody agreed to.
            async Task Asked(string what){
                await Pick("one.txt","two.txt");await Turn("Delete these files.");
                bool asks=Answer.Text.Contains("to the Recycle Bin") && Answer.Text.EndsWith('?') && Answer.Text.Contains("one.txt") && Answer.Text.Contains("two.txt") && windowsOpen!=nothingOpen;
                Is(asks && Tree()==start,what+": it asks first and names both files");
                // Without the question, "nothing is deleted" would prove nothing.
                if(!asks)throw new InvalidOperationException("The question did not open, so the rest can’t be judged.");
            }
            Fresh();await Asked("no answer");await Task.Delay(3000);Is(Tree()==start,"no answer: nothing is deleted");
            windowsOpenUntil=Now-1;await Turn("Yes.");Is(Tree()==start,"a yes after the question has expired: nothing is deleted");
            foreach(string no in new[]{"No.","Never mind.","No, keep them.","Don't."}){
                Fresh();await Asked(no);await Turn(no);Is(Tree()==start,no+" Nothing is deleted");
                Reply();await Turn("Yes.");Is(Tree()==start,no+" Then yes: still nothing");
            }
            foreach(string other in new[]{"What time is it?","Sort by name."}){
                Fresh();await Asked(other);await Turn(other);Reply();await Turn("Yes.");Is(Tree()==start,other+" Then yes: nothing is deleted");
            }
            Fresh();await Asked("okay");await Turn("Okay.");Is(Tree()==start && Answer.Text.EndsWith('?'),"okay only asks again");await Turn("No.");Is(Tree()==start,"and no still counts");
            Fresh();await Asked("stop");Say("Stop.");await Idle();Reply();await Turn("Yes.");Is(Tree()==start,"stop, then yes: nothing is deleted");
            Fresh();await Asked("other sound");ExplorerProbe.Sound=true;Say("Yes.");Is(await Until(()=>mode==4) && Tree()==start,"a yes while another app plays sound: a button, and nothing is deleted");
            await Task.Delay(500);StopSession();await Idle();Is(Tree()==start,"cancel at that button: nothing is deleted");ExplorerProbe.Sound=false;
            Fresh(false);await Pick("one.txt","two.txt");Say("Delete these files.");Is(await Until(()=>mode==4) && Tree()==start,"automatic actions off: a button, and nothing is deleted");
            Say("Yes.");await Task.Delay(500);Is(Tree()==start,"a spoken yes doesn’t press the button");
            StopSession();await Idle();Is(Tree()==start,"cancel at the button: nothing is deleted");
            Is(reports.Count==0,"no job was reported");

            // The yes is for the files as they were.
            Fresh();await Asked("changed");File.WriteAllText(At("one.txt"),"newer work, longer than before");await Turn("Yes.");
            Is(Here("one.txt","keep.txt","report.pdf","Old") && !Here("two.txt") && File.ReadAllText(At("one.txt")).StartsWith("newer"),"a file changed after the question stays");
            Is(reports.Count==1 && reports[0].Changes.Length==1 && File.Exists(reports[0].Changes[0].To) && File.ReadAllText(reports[0].Changes[0].To)=="two.txt","the other one is in the Recycle Bin, whole");
            Fresh();await Pick("Old");await Turn("Delete this folder.");Is(Here("Old/deep/inside.txt"),"a folder waits too");
            File.WriteAllText(At("Old/deep/new.txt"),"saved later");await Turn("Yes.");Is(Here("Old/deep/inside.txt","Old/deep/new.txt"),"work saved deep in the folder after the question stays");
            Fresh();await Pick("one.txt");await Turn("Delete this file.");await Turn("Yes, delete it.");Is(!Here("one.txt") && Here("keep.txt","report.pdf","Old/deep/inside.txt"),"yes, delete it: only that file goes");
            Is(reports.Count==1 && reports[0].Changes is [{Kind:"recycle"} gone] && File.Exists(gone.To),"and it is in the Recycle Bin");
            await Turn("Undo the job.");Is(Answer.Text.Contains("Recycle Bin"),"undo says where it is: "+Answer.Text);

            // Undo, and names that are taken.
            Fresh();await Pick("keep.txt");string before=Tree();
            await Turn("Rename this file to kept.txt.");Is(Here("kept.txt") && !Here("keep.txt"),"rename");
            await Turn("Undo the job.");if(!Here("keep.txt"))await Turn("Yeah, undo it.");Is(Tree()==before,"undo gives the old name back");
            Fresh();await Pick("keep.txt","report.pdf");await Turn("Move these to a new folder called Papers.");Is(Here("Papers/keep.txt","Papers/report.pdf") && !Here("keep.txt"),"move into a new folder");
            await Turn("Undo the job.");if(!Here("keep.txt"))await Turn("Yes.");Is(Tree()==before,"undo puts both back and takes the empty folder away");
            Directory.CreateDirectory(At("Papers"));File.WriteAllText(At("Papers/keep.txt"),"another file");
            Fresh();await Pick("keep.txt");await Turn("Move this to Papers.");Is(File.ReadAllText(At("Papers/keep.txt"))=="another file" && Here("keep.txt"),"a taken name is never replaced: "+Answer.Text);
            await Turn("No.");Is(File.ReadAllText(At("Papers/keep.txt"))=="another file" && Here("keep.txt"),"no leaves both");
            Fresh();await Pick("keep.txt");await Turn("Copy this to Old.");Is(Here("Old/keep.txt","keep.txt"),"copy");
            File.WriteAllText(At("Old/keep.txt"),"worked on since");await Turn("Undo the job.");await Turn("Yes.");Is(Here("Old/keep.txt") && File.ReadAllText(At("Old/keep.txt"))=="worked on since","undo leaves a changed copy alone");

            Fresh();await Pick("report.pdf");await Turn("Rename this file to moved.pdf.");File.Delete(At("moved.pdf"));File.WriteAllText(At("moved.pdf"),"a new file, made at once");
            await Turn("Undo the job.");await Turn("Yes.");Is(Here("moved.pdf") && !Here("report.pdf") && File.ReadAllText(At("moved.pdf")).StartsWith("a new"),"undo leaves a new file with the same name alone: "+Answer.Text);
            File.Move(At("moved.pdf"),At("report.pdf"));

            // What somebody did since is said first, and nothing of it is lost.
            Fresh();await Pick("keep.txt");await Turn("Rename this file to kept.txt.");File.WriteAllText(At("kept.txt"),"edited since");await Turn("Undo that.");
            Is(Here("kept.txt") && Answer.Text.Contains("has changed since"),"an edited file is named first: "+Answer.Text);await Turn("Yes, undo it.");Is(Here("keep.txt") && File.ReadAllText(At("keep.txt"))=="edited since","and goes back with the edits");
            Fresh();await Pick("keep.txt");await Turn("Rename this file to kept.txt.");File.WriteAllText(At("keep.txt"),"a new one");await Turn("Undo that.");
            Is(File.ReadAllText(At("keep.txt"))=="a new one" && Here("kept.txt"),"a new file with the old name is never replaced: "+Answer.Text);File.Delete(At("kept.txt"));
            Fresh();await Pick("keep.txt");await Turn("Rename this file to kept.txt.");await Turn("Undo.");Is(Here("keep.txt") && !Here("kept.txt"),"undo alone, with the folder in front, is the job: "+Answer.Text);

            await AcrossPart(Is,x=>log.WriteLine(x),Turn,()=>Fresh(),Pick,At,reports);

            // The folder's own search and Properties, last seen in File Explorer itself.
            Fresh();await Turn("Open this folder's properties.");var box=Desktop.WindowsOf("explorer").FirstOrDefault(h=>Desktop.AutomationClass(h)=="#32770");
            Is(box!=0 && Desktop.Name(box).Contains(Path.GetFileName(root)) && Answer.Text.StartsWith("Here are"),"properties of this folder: "+(box==0?"no window":Desktop.Name(box))+" · "+Answer.Text);
            if(box!=0)TrialClose(box,0x10,0,0);
            Fresh();await Turn("Search for keep.");Is(Answer.Text.StartsWith("Searched"),"search in the folder: "+Answer.Text);
            foreach(var v in await Views())log.WriteLine($"NOTE window “{v.Title}” folder “{(v.Folder==""?"none":"a folder")}”");
            int waited=0;string[] shown=[];
            for(;waited<40 && !shown.Any(p=>p.EndsWith("keep.txt"));waited++){await Task.Delay(250);try{shown=await DirectTurns.Sta(()=>shell.Order(shell.Views().First(v=>v.Folder=="")));}catch(InvalidOperationException){}}
            log.WriteLine("NOTE the results are in "+((await Views()).FirstOrDefault(v=>v.Folder=="")?.Window==ExplorerProbe.Window?"the same window":"a window of their own"));
            Is(shown.Any(p=>p.EndsWith("keep.txt")) && !shown.Any(p=>p.EndsWith("report.pdf")),$"only what fits is shown: {string.Join(", ",shown.Select(Path.GetFileName))}");
            Fresh();await Turn("Search for report.");Is(Answer.Text.StartsWith("Searched “GodviewTest"),"a second search stays in the same folder: "+Answer.Text);
            Is(ExplorerShell.TitleOf("“cake” in Food","cake") && ExplorerShell.TitleOf("cake","cake") && !ExplorerShell.TitleOf("“pancakes” in Food","cake") && !ExplorerShell.TitleOf("pancakes","cake"),"an earlier title is not this search");
            Fresh();await Turn("Search for zebracake.");Is(Answer.Text.Contains("nothing so far") && Answer.Text.Contains("on Google"),"nothing fits: "+Answer.Text);
            Is(ReadSearch("search for zebracake",Answer.Text) is ("","zebracake"),"the words are kept for “on Google”");
            await DirectTurns.Sta(()=>{dynamic app=Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application",true)!)!;foreach(dynamic? w in app.Windows())if(w!=null && (nint)Convert.ToInt64(w.HWND)==ExplorerProbe.Window)w.Navigate(root);return 0;});
            for(int i=0;i<40 && await View()==null;i++)await Task.Delay(250);

            // What it shows.
            Fresh();await Turn("Select all PDFs.");Is((await View())?.Selected.Select(Path.GetFileName).SequenceEqual(["report.pdf"])==true,"select all PDFs");
            Fresh();await Turn("Sort by name.");var order=await DirectTurns.Sta(()=>shell.Order(shell.Views().First(v=>v.Folder.Equals(root,StringComparison.OrdinalIgnoreCase))));
            Is(order.Length>=4 && Array.FindIndex(order,p=>p.EndsWith("keep.txt"))<Array.FindIndex(order,p=>p.EndsWith("report.pdf")),"sort by name: "+Answer.Text);
            Fresh();await Turn("Show as details.");Is(!Answer.Text.Contains("kept another") && !Answer.Text.Contains("didn’t"),"show as details: "+Answer.Text);
            if(await DirectTurns.Sta(()=>Office.Sheets(0).Missing()) is string missing){Fresh();await Turn("Put 5 in B3 in Excel.");Is(Answer.Text.Contains(missing),"without Excel it says so: "+Answer.Text);}
            else log.WriteLine("NOTE Excel is open here, so the missing Excel check was left out");
        }catch(Exception e){failed++;log.WriteLine("FAIL trial "+e);Environment.ExitCode=1;}
        finally{
            DirectTurns.Finished-=reports.Add;
            // Closes only the window or tab that shows this trial's own folder, then removes only its own folder.
            try{await DirectTurns.Sta(()=>{dynamic app=Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application",true)!)!;foreach(dynamic? w in app.Windows())if(w!=null && Convert.ToInt64(w.HWND)==ExplorerProbe.Window.ToInt64() && ((string)w.Document.Folder.Self.Path).StartsWith(root,StringComparison.OrdinalIgnoreCase)){w.Quit();break;}return 0;});}catch(Exception e){log.WriteLine("NOTE the window stayed open: "+e.GetType().Name);}
            for(int i=0;i<10 && Directory.Exists(root);i++)try{Directory.Delete(root,true);}catch(IOException){await Task.Delay(300);}catch(UnauthorizedAccessException){await Task.Delay(300);}
            log.WriteLine($"Passed {passed}, failed {failed}");
            if(failed==0)log.WriteLine("END OF EXPLORER TRIAL");
        }
    }
}
