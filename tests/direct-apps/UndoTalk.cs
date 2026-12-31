using DrewOrbit;

/// <summary>"Undo that" after real jobs, through the shipped DirectTurn.cs and UndoTurn.cs.</summary>
static class UndoTalk
{
    internal static async Task Run(Action<bool,string> check,Func<(Popup,FakeExplorer,string)> folder,Func<(Popup,FakeSheets)> book)
    {
        // .NET guesses a creation time on Linux, so the test asks the file system.
        if(!OperatingSystem.IsWindows())UndoFiles.Identity=path=>{
            using var s=System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("stat",["-c","%i %.W",path]){RedirectStandardOutput=true})!;
            string text=s.StandardOutput.ReadToEnd();s.WaitForExit();return "n"+text.Trim().Replace(' ','-');};
        Popup p=null!;FakeExplorer pc=null!;string root="";
        void Fresh(){UndoLog.Clear();(p,pc,root)=folder();UndoFiles.HasBin=_=>true;var shell=pc;UndoFiles.Recycle=x=>shell.Recycle(x);}
        string At(params string[] n)=>Path.Combine([root,..n]);
        string Tree()=>string.Join("|",Directory.EnumerateFileSystemEntries(root,"*",SearchOption.AllDirectories).Where(x=>!x.StartsWith(At("bin"))).Order(StringComparer.Ordinal).Select(x=>Path.GetRelativePath(root,x)+(File.Exists(x)?"="+File.ReadAllText(x):"")));

        Fresh();string start=Tree();await p.Say("Move these to Documents.");await p.Say("Undo that.");
        check(Tree()==start && p.Said.StartsWith("I undid 2 changes: moved b.pdf, moved a.pdf."),"a move goes back: "+p.Said);
        await p.Say("Undo that.");check(Tree()==start && p.Said=="(not mine)","and only once: "+p.Said);
        Fresh();pc.Windows[0]=pc.Windows[0] with{Selected=[At("Downloads","a.pdf")]};await p.Say("Rename this file to Report.");await p.Say("Put it back.");check(Tree()==start,"a rename: "+p.Said);
        Fresh();await p.Say("Make a folder called Papers and then move all PDFs into it.");check(File.Exists(At("Downloads","Papers","a.pdf")),"made and filled");
        await p.Say("Undo that.");check(p.Asking2 && Tree()!=start && p.Said.Contains("removes 1 new folder if empty"),"removing the new folder asks: "+p.Said);await p.Say("Yes, undo it.");check(Tree()==start,"both parts are one job: "+p.Said);
        foreach(string no in new[]{"No.","What time is it?","Yes, delete a.pdf."}){
            Fresh();await p.Say("Copy these to Documents.");string copied=Tree();await p.Say("Undo that.");check(p.Asking2 && Tree()==copied && p.Said.Contains("Recycle Bin"),"taking copies away asks");
            await p.Say(no);check(Tree()==copied,no+" leaves them: "+p.Said);await p.Say("Yes.");check(Tree()==copied,no+" Then yes: still there");
        }
        Fresh();await p.Say("Copy these to Documents.");await p.Say("Undo that.");await p.Say("Okay.");check(p.Asking2,"okay asks again");await p.Say("Undo it.");check(Tree()==start,"yes takes the copies away: "+p.Said);
        // Somebody worked in it since.
        Fresh();await p.Say("Copy these to Documents.");File.WriteAllText(At("Documents","a.pdf"),"my own work");await p.Say("Undo that.");await p.Say("Yes.");
        check(File.ReadAllText(At("Documents","a.pdf"))=="my own work" && !File.Exists(At("Documents","b.pdf")) && p.Said.Contains("I left this alone: copied a.pdf"),"a copy somebody worked in stays: "+p.Said);
        Fresh();await p.Say("Move these to Documents.");File.WriteAllText(At("Downloads","a.pdf"),"a new one");await p.Say("Undo that.");
        check(File.ReadAllText(At("Downloads","a.pdf"))=="a new one" && File.ReadAllText(At("Documents","a.pdf"))=="a.pdf" && File.Exists(At("Downloads","b.pdf")) && p.Said.Contains("something new has its old name"),"a new file with the old name is never replaced: "+p.Said);
        Fresh();await p.Say("Move these to Documents.");File.AppendAllText(At("Documents","a.pdf")," edited");await p.Say("Undo that.");
        check(p.Asking2 && File.Exists(At("Documents","a.pdf")) && p.Said.EndsWith("“a.pdf” has changed since and goes back with those changes. Do you want that?"),"an edited file is named first: "+p.Said);await p.Say("Yes.");check(File.ReadAllText(At("Downloads","a.pdf"))=="a.pdf edited","and goes back with the edits");
        Fresh();await p.Say("Move these to Documents.");File.Delete(At("Documents","a.pdf"));Thread.Sleep(20);File.WriteAllText(At("Documents","a.pdf"),"another");await p.Say("Undo that.");
        check(File.ReadAllText(At("Documents","a.pdf"))=="another" && !File.Exists(At("Downloads","a.pdf")),"another file in its place stays: "+p.Said);
        // Only the last job.
        Fresh();await p.Say("Move these to Documents.");pc.Windows[0]=pc.Windows[0] with{Selected=[At("Downloads","c.pdf")]};await p.Say("Delete this file.");await p.Say("Yes.");string after=Tree();
        foreach(string words in new[]{"Undo that.","Undo the job."}){await p.Say(words);check(Tree()==after && p.Said.StartsWith("I can’t undo my last job.") && p.Said.Contains("it is in the Recycle Bin"),"not an older one instead of a delete: "+words+" "+p.Said);}
        Fresh();await p.Say("Move these to Documents.");after=Tree();await p.Say("What time is it?");await p.Say("Undo that.");check(Tree()==after && p.Said.StartsWith("Do you mean my last job"),"after another request it asks: "+p.Said);await p.Say("Undo the job.");check(Tree()==start,"then it does: "+p.Said);
        var clock=UndoLog.Clock;
        Fresh();await p.Say("Move these to Documents.");UndoLog.Clock=()=>clock().AddHours(1);await p.Say("Undo that.");check(p.Said.StartsWith("Do you mean my last job"),"with a folder in front it never falls through to File Explorer’s own undo: "+p.Said);
        Desktop.App="notepad";await p.Say("Undo that.");check(p.Said=="(not mine)","an hour later in another app it is that app’s: "+p.Said);UndoLog.Clock=clock;
        Fresh();await p.Say("Undo that.");check(p.Said=="(not mine)","no job: "+p.Said);await p.Say("Undo the job.");check(p.Said.StartsWith("I have no changes to undo"),"and says so: "+p.Said);
        Fresh();p.StopAfter=1;await p.Say("Move these to Documents.");p.StopAfter=int.MaxValue;await p.Say("Undo that.");check(Tree()==start,"a stopped job goes back too: "+p.Said);
        Fresh();p.Navigate.IsChecked=false;await p.Say("Move these to Documents.");p.Buttons.Clear();await p.Say("Undo that.");check(p.Buttons.SequenceEqual(["Undo"]) && Tree()==start,"automatic actions off: the button first");

        Fresh();await p.Say("Undo.");check(p.Said=="(not mine)","undo alone, with no job, is File Explorer’s: "+p.Said);await p.Say("Move these to Documents.");await p.Say("Undo.");check(Tree()==start,"after a job it is the job: "+p.Said);
        Fresh();await p.Say("Move these to Documents.");Desktop.App="notepad";await p.Say("Undo.");check(p.Said=="(not mine)","in another app it is that app’s");

        foreach(string back in new[]{"Undo the move.","Put the files back.","Can you put them back?","Undo that move."}){Fresh();await p.Say("Move these to Documents.");await p.Say(back);check(Tree()==start,"names what it did: "+back+": "+p.Said);}
        Fresh();await p.Say("Undo the move.");check(p.Said=="(not mine)","no job: it belongs to the app in front");
        Fresh();await p.Say("Move these to Documents.");string there=Tree();await p.Say("Undo the rename.");check(Tree()==there && p.Said.StartsWith("Do you mean my last job (moved"),"another kind of job is not taken: "+p.Said);
        Fresh();await p.Say("Move these to Documents.");await p.Say("Sort by name.");await p.Say("Undo that.");check(Tree()==there && p.Said.StartsWith("Do you mean my last job (moved"),"after sorting the view it asks: "+p.Said);await p.Say("Undo the job.");check(Tree()==start,"and then does it: "+p.Said);

        Fresh();await p.Say("Copy these to Documents.");string twice=Tree();await p.Say("Undo that.");check(Tree()==twice && p.Asking2,"a copy asks first");foreach(string heard in new[]{"Okay.","Sure.","Alright."}){await p.Say(heard);check(Tree()==twice && p.Asking2,"it asks again after "+heard);}await p.Say("Undo the copy.");check(Tree()!=twice && !p.Asking2,"and undo the copy is a yes: "+p.Said);

        // Excel.
        FakeSheets xl;Dictionary<(int,int),string> cells=null!;var real=DirectTurns.Excel;
        void Book(){UndoLog.Clear();(p,xl)=book();var now=xl;DirectTurns.Excel=(_,_)=>now;cells=new(xl.At);}
        bool Back()=>xl.At.Where(x=>x.Value!="").OrderBy(x=>x.Key).SequenceEqual(cells.Where(x=>x.Value!="").OrderBy(x=>x.Key));
        try{
            xl=null!;
            foreach(string words in new[]{"Put 5 in B3.","Clear B2 to B3.","Sort by Price highest first.","Add a column called Double that is Price times 2.","Add a row with Lamp and 30."}){
                Book();await p.Say(words);if(p.Asking)await p.Say("Yes.");bool did=!Back();await p.Say("Undo that.");check(did && Back() && xl.Saves==0 && p.Said.StartsWith("I undid "),"Excel: "+words+" "+p.Said);
            }
            Book();await p.Say("Put 5 in B3.");await p.Say("Yes.");xl.At[(3,2)]="7";await p.Say("Undo that.");check(xl.At[(3,2)]=="7" && p.Said.StartsWith("I didn’t undo anything.") && p.Said.Contains("the cells changed since then"),"a cell somebody changed stays: "+p.Said);
            Book();await p.Say("Filter Price over 100.");await p.Say("Undo that.");check(p.Said.Contains("clear the filter"),"a filter says how: "+p.Said);
            Book();await p.Say("Put 5 in B3.");await p.Say("Yes.");xl.None="Excel isn’t open. Open the workbook first, then ask again.";await p.Say("Undo that.");check(p.Said.Contains("Excel isn’t open"),"Excel is closed: "+p.Said);
        }finally{DirectTurns.Excel=real;UndoLog.Clear();}
    }
}
