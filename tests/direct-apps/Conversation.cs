namespace DrewOrbit;

// The parts of the window that DirectTurn.cs uses, as small as they can be.
sealed class ExplorerShell:IExplorer
{
    public ExplorerView[] Views()=>[];public string[] Order(ExplorerView v)=>[];public string? Sort(ExplorerView v,string c,bool d)=>null;public string? Show(ExplorerView v,string h)=>null;
    public void Mark(ExplorerView v,string p,bool on,bool clear){}public void Clear(ExplorerView v){}public string Recycle(string p)=>throw new NotSupportedException();public string? Place(string n)=>null;
}
static class Desktop
{
    internal static string App="explorer";
    internal static bool Browser(nint h)=>App=="chrome";internal static string AppOf(nint h)=>App;internal static bool FolderWindow(nint h)=>App=="explorer";
}
static class Intent{internal static bool IsDiscussion(string q)=>q.StartsWith("how do I",StringComparison.OrdinalIgnoreCase);}
sealed class Switch{internal bool? IsChecked=true;}
sealed class Loop
{
    internal sealed class Work<T>(Task<T> task){internal Task<T> Task=>task;}
    internal Work<T> InvokeAsync<T>(Func<T> work)=>new(Task.FromResult(work()));
    internal Work<int> BeginInvoke(Action work){work();return new(Task.FromResult(0));}
}
public partial class Popup
{
    sealed record WindowsOpen(object? Ask,IntPtr Window,object? Pages,bool Fix,DirectAsk? Direct=null);
    static readonly WindowsOpen nothingOpen=new(null,0,null,false);
    WindowsOpen waiting=nothingOpen;
    internal Switch Navigate=new();
    Loop Dispatcher=new();
    bool windowsPrivate;object? session;
    internal string Said="",Shown="";internal List<string> Buttons=[];
    internal int StopAfter=int.MaxValue,Gates;internal bool Refuse;internal bool Private=>windowsPrivate;
    CancellationTokenSource source=new();
    void Ask(WindowsOpen open,int seconds)=>waiting=open;
    void State(int mode,string text){}
    void Caption(string text)=>Shown=text;
    Task TaskCheckpoint(CancellationToken t){if(++Gates>StopAfter)source.Cancel();t.ThrowIfCancellationRequested();return Task.CompletedTask;}
    void RequireReadyToDispatch(){}
    // The real one shows a button when automatic actions are off, and waits.
    Task AllowWindowsStep(string q,string question,string button,CancellationToken token){if(Navigate.IsChecked!=true){Buttons.Add(button);if(Refuse)throw new OperationCanceledException();}return Task.CompletedTask;}
    internal void Use(IExplorer e)=>explorer=e;
    internal async Task<string?> Say(string words)
    {
        var open=waiting;waiting=nothingOpen;windowsPrivate=false;source=new();Gates=0;
        try{return Said=await DirectTurn(words,words.TrimEnd('.','?'),7,open,source.Token)??"(not mine)";}
        catch(OperationCanceledException){return Said="(stopped)";}
    }
    internal string? Click(string reply)=>waiting.Direct is {} ask?DirectClick(ask,reply)?.What:null;
    internal bool? YesNo=>waiting.Direct?.YesNo;
    internal bool Asking=>waiting.Direct!=null;
}
static class Conversation
{
    internal static async Task Run(Action<bool,string> check,Func<string> folder)
    {
        string root="";Popup p=new();FakeExplorer pc=null!;var reports=new List<JobReport>();
        DirectTurns.Finished+=reports.Add;
        string Down(string n)=>Path.Combine(root,"Downloads",n);
        string Tree()=>string.Join("|",Directory.EnumerateFileSystemEntries(root,"*",SearchOption.AllDirectories).Order());
        void Fresh(bool automatic=true,string app="explorer")
        {
            if(root!="")Directory.Delete(root,true);
            root=folder();foreach(string n in new[]{"a.pdf","b.pdf","c.pdf"})File.WriteAllText(Down(n),n);
            pc=new(root);pc.Windows.Add(new(7,Path.Combine(root,"Downloads"),"Downloads",[Down("a.pdf"),Down("b.pdf")]));
            p=new();p.Navigate.IsChecked=automatic;p.Use(pc);Desktop.App=app;reports.Clear();
        }
        try{
            Fresh();await p.Say("Move these to Documents.");check(p.Said.StartsWith("Moved") && !File.Exists(Down("a.pdf")) && p.Private && reports.Count==1 && DirectTurns.Log.Last==reports[0],"a clear request runs at once: "+p.Said);
            Fresh();DirectTurns.StampOf=to=>Path.GetFileName(to)+(File.Exists(to)?" there":"");await p.Say("Move these to Documents.");check(reports[0].Changes.Select(c=>c.Stamp).SequenceEqual(["a.pdf there","b.pdf there"]),"each change is stamped at once");DirectTurns.StampOf=null;
            Fresh();await p.Say("Delete these files.");check(p.Asking && File.Exists(Down("a.pdf")),"deleting waits");
            check(p.Click("yes")==p.Said && p.Click("okay")==null && p.Click("what time is it")==null,"over other sound only the yes needs a click");
            await p.Say("Okay.");check(p.Asking && File.Exists(Down("a.pdf")),"okay asks again");await p.Say("Yes.");check(!File.Exists(Down("a.pdf")) && !p.Asking && p.Said.StartsWith("Moved"),"yes deletes: "+p.Said);
            Fresh();await p.Say("Delete these files.");check(p.YesNo==true,"a yes or no question");await p.Say("Make a new folder.");check(p.YesNo==false,"a name is no yes or no");
            Fresh();await p.Say("Delete these files.");await p.Say("No.");await p.Say("Yes.");check(File.Exists(Down("a.pdf")),"no, then yes: nothing");
            Fresh();string before=Tree();await p.Say("Make a folder called Taxes tomorrow.");string asked=p.Said;check(p.Asking && Tree()==before,"a time in a name asks");
            await p.Say("Yes, make it tomorrow.");check(p.Asking && p.Said==asked && Tree()==before,"a yes with a time asks again: "+p.Said);
            Fresh();await p.Say("Delete everything except c.pdf.");await p.Say("Yes, delete c.pdf.");check(p.Asking && File.Exists(Down("a.pdf")) && File.Exists(Down("c.pdf")),"a yes that names a file deletes nothing: "+p.Said);
            Fresh();await p.Say("Delete these files.");await p.Say("What time is it?");await p.Say("Yes.");check(File.Exists(Down("a.pdf")),"yes counts only for the next turn");
            Fresh();await p.Say("Delete these files.");await p.Say("Sort by name.");check(pc.Did.SequenceEqual(["sort:name:up"]) && File.Exists(Down("a.pdf")),"another request replaces the question");
            Fresh(false);await p.Say("Delete these files.");check(p.Buttons.SequenceEqual(["Move to Recycle Bin"]) && !p.Asking && !File.Exists(Down("a.pdf")),"automatic actions off: one button, no second question");
            Fresh(false);p.Refuse=true;await p.Say("Move these to Documents.");check(File.Exists(Down("a.pdf")) && reports.Count==0,"the button was not pressed");
            Fresh();p.StopAfter=1;await p.Say("Move these to Documents.");check(p.Said=="(stopped)" && !File.Exists(Down("a.pdf")) && File.Exists(Down("b.pdf")) && reports.Single() is{Stopped:true,Done:1} && p.Shown.StartsWith("Stopped. Moved “a.pdf”"),"stop reports how far it got: "+p.Shown);
            Fresh();await p.Say("Make a folder called Papers and then move all PDFs into it.");check(File.Exists(Path.Combine(root,"Downloads","Papers","c.pdf")) && reports.Count==2,"two parts: "+p.Said);
            Fresh();await p.Say("Make a new folder.");check(p.Said=="What should I call the new folder?","asks for a name");await p.Say("Taxes 2027.");check(Directory.Exists(Down("Taxes 2027")),"the answer is the name: "+p.Said);
            Fresh();await p.Say("Make a new folder.");foreach(string no in new[]{"no","what time is it","volume down","sort by name","hold on","yes"})check(p.Click(no)==null,"over other sound, no name to confirm: "+no);
            foreach(string name in new[]{"Taxes 2027","call it Volume down","show photos"})check(p.Click(name)=="Is this the name? “"+name+"”","a name needs a click there: "+name);
            Fresh();pc.Unclear="I couldn’t tell which tab is in view.";await p.Say("Make a folder called Taxes and move these into it.");check(Directory.Exists(Down("Taxes")) && File.Exists(Down("a.pdf")) && p.Said.Contains("Taxes") && p.Said.EndsWith(pc.Unclear),"a problem in the second part still tells the first: "+p.Said);
            Fresh();await p.Say("Make a new folder.");await p.Say("Open Chrome.");check(p.Said=="(not mine)" && !Directory.Exists(Down("Open Chrome")),"another request is not a name");
            Fresh();File.WriteAllText(Path.Combine(root,"Documents","a.pdf"),"x");await p.Say("Move these to Documents.");check(p.Asking && p.Said.EndsWith("a number added to the new one?"),"a taken name offers both: "+p.Said);await p.Say("Yes.");check(File.Exists(Path.Combine(root,"Documents","a (2).pdf")),"both kept");
            Fresh();await p.Say("How do I delete these files?");check(p.Said=="(not mine)","a question about how is not a request");await p.Say("Sort by date?");check(p.Said=="(not mine)","nor is a doubt");
            Fresh(app:"chrome");await p.Say("Delete these files.");check(p.Said=="(not mine)" && !p.Private,"not in a browser");
            Fresh();pc.Windows.Clear();pc.Windows.Add(new(8,Path.Combine(root,"Documents"),"Documents",[Path.Combine(root,"Documents","x")]));pc.Windows.Add(new(9,Path.Combine(root,"Downloads"),"Downloads",[Down("a.pdf")]));Desktop.App="notepad";
            await p.Say("Delete the selected files.");check(p.Said.StartsWith("Which folder do you mean"),"which folder");check(p.Click("the second one")=="Use “Downloads”?" && p.Click("open chrome")==null,"and a choice needs one too");await p.Say("Downloads.");check(p.Said.StartsWith("Move 1 file to the Recycle Bin") && p.Asking,"then the usual question");await p.Say("Yes.");check(!File.Exists(Down("a.pdf")),"without repeating the request");


            // What the first review found.
            foreach(string words in new[]{"Hold on.","I don't know yet.","Wait, let me think.","Um.","Yes.","Okay.","I'm not sure.","Give me a second.","You choose.","One moment please."}){
                Fresh();await p.Say("Make a new folder.");int n=Directory.GetDirectories(Down("")).Length;await p.Say(words);check(p.Asking && p.Said=="What should I call the new folder?" && Directory.GetDirectories(Down("")).Length==n,"still thinking: "+words+" "+p.Said);
                await p.Say("Taxes.");check(Directory.Exists(Down("Taxes")),"the name can still come after "+words);
            }
            foreach(string words in new[]{"Nothing.","Never mind.","Forget it.","No, never mind.","None.","I don't want one.","Don't.","Don't make it.","No, don't.","No, wait.","Not yet.","Not.","I changed my mind.","Scratch that.","Don't bother.","Leave it out.","Undo that."}){Fresh();await p.Say("Make a new folder.");int n=Directory.GetDirectories(Down("")).Length;await p.Say(words);check(!p.Asking && Directory.GetDirectories(Down("")).Length==n,"no folder: "+words+" "+p.Said);}
            foreach(string name in new[]{"Waiting list","Nothing Hill","Yes prints","Moments","Okay Corral","Wait times","Notes","Nothing Hill","Show photos","Set lists","Volume 2","Scrolls","New songs","Leave requests","Stopwatch","Typewriters"}){Fresh();await p.Say("Make a new folder.");await p.Say(name+".");check(Directory.Exists(Down(name)),"still a name: "+name+" "+p.Said);}
            foreach(string words in new[]{"Volume down.","Scroll down.","Press enter.","Type hello.","Minimize this.","Next tab.","Show me my downloads.","Set the volume to 20."}){Fresh();await p.Say("Make a new folder.");int n=Directory.GetDirectories(Down("")).Length;await p.Say(words);check(p.Said=="(not mine)" && !p.Asking && Directory.GetDirectories(Down("")).Length==n,"a command goes to its own route: "+words+" "+p.Said);}
            foreach(var (words,name) in new[]{("Call it no idea.","no idea"),("“Don't open”","Don't open"),("Name it scroll down.","scroll down")}){Fresh();await p.Say("Make a new folder.");await p.Say(words);check(Directory.Exists(Down(name)),"called by name: "+words+" "+p.Said);}
            foreach(string words in new[]{"Move these to a folder called Taxes tomorrow.","Move these to a folder called Taxes tonight.","Move these to a new folder called Taxes when it's done.","Copy these to a folder called Taxes if there is room.","Copy these to a folder called Taxes but not yet.","Move these to a folder called Taxes after lunch.","Make a folder called Taxes once I leave.","Make a folder called Taxes later.","Make a folder called Taxes in 5 minutes.","Rename a.pdf to Taxes tomorrow.","Make a folder called Taxes at 5 pm."}){
                Fresh();string was=Tree();await p.Say(words);check(p.Asking && p.Said.StartsWith("Is “Taxes ") && p.Said.Contains("the whole name?") && Tree()==was,"later or the name? "+words+" "+p.Said);
                await p.Say("No.");check(!p.Asking && Tree()==was,"no: nothing happens");
                await p.Say(words);await p.Say("Yes.");check(Tree()!=was && Tree().Contains("Taxes "),"yes: it is the name. "+p.Said);
            }
            foreach(string words in new[]{"Copy these to Taxes but not yet.","Move these to Documents after lunch.","Move these to Documents once I leave.","Delete these files after lunch.","Delete these files once I leave."}){Fresh();Directory.CreateDirectory(Down("Taxes"));string was=Tree();await p.Say(words);check(Tree()==was && (p.Said=="(not mine)" || p.Said.Contains("the whole name?")),"not now: "+words+" "+p.Said);}
            foreach(string words in new[]{"Make a folder called \"Taxes tomorrow\".","Move these to a folder called “Taxes tomorrow”."}){Fresh();await p.Say(words);check(Directory.Exists(Down("Taxes tomorrow")),"quotes leave no doubt: "+p.Said);}
            foreach(string name in new[]{"After Hours","Tomorrow","Notes 2027"}){Fresh();await p.Say("Make a folder called "+name+".");check(Directory.Exists(Down(name)),"an ordinary name: "+name+" "+p.Said);}
            Fresh();Directory.CreateDirectory(Down("Old/deep"));File.WriteAllText(Down("Old/deep/a.txt"),"a");pc.Windows[0]=pc.Windows[0] with{Selected=[Down("Old")]};await p.Say("Delete these files.");File.WriteAllText(Down("Old/deep/new.txt"),"later");await p.Say("Yes.");check(File.Exists(Down("Old/deep/new.txt")) && p.Said.Contains("it changed after I asked"),"work added deep in a folder after the question: "+p.Said);
            await p.Say("Delete these files.");File.WriteAllText(Down("Old/deep/a.txt"),"longer");await p.Say("Yes.");check(Directory.Exists(Down("Old")),"or a file in it that changed");
            await p.Say("Delete these files.");await p.Say("Yes.");check(!Directory.Exists(Down("Old")),"an unchanged one goes: "+p.Said);
            var real=ExplorerJobs.Drive;ExplorerJobs.Drive=x=>x.Contains("Documents")?"D":"C";
            try{
                foreach(bool bin in new[]{true,false}){
                    Fresh();if(!bin)pc.NoBin="this drive has no Recycle Bin";Directory.CreateDirectory(Down("Trip"));File.WriteAllText(Down("Trip/p.jpg"),"p");pc.Windows[0]=pc.Windows[0] with{Selected=[Down("Trip")]};await p.Say("Move these to Documents.");
                    check(File.Exists(Path.Combine(root,"Documents","Trip","p.jpg")) && Directory.Exists(Down("Trip"))==!bin && reports[0].Changes.Single() is var change && change.Kind==(bin?"move-drive":"copy") && change.To==Path.Combine(root,"Documents","Trip"),"a folder moved to another drive is one change: "+p.Said);
                    check(p.Said.StartsWith("Moved “Trip”") || !bin,"and is told as a move");
                }
            }finally{ExplorerJobs.Drive=real;}
        }finally{DirectTurns.Finished-=reports.Add;if(root!="" && Directory.Exists(root))Directory.Delete(root,true);}
    }
}
