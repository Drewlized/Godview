using DrewOrbit;

// The File Explorer and Excel jobs, with a stand-in for DirectJobs.cs that has the agreed shape.
static class Direct{
    internal static async Task<int> Run(Action<bool,string> check,Func<string[],string> path,Action fresh,Func<string> tree,Func<Task<UndoResult>> undo){
        string P(params string[] p)=>path(p);
        fresh();UndoLog.Begin("tidy up");
        string[][] was=[["1"]],now=[["2"]];var made=new List<JobChange>();
        void Did(string kind,string from,string to)=>made.Add(new(kind,from,to,Stamp:DirectTurns.StampOf?.Invoke(to)));
        Directory.CreateDirectory(P("T"));Did("create-folder","",P("T"));
        File.Move(P("a.txt"),P("T","a.txt"));Did("move",P("a.txt"),P("T","a.txt"));
        File.Move(P("T","a.txt"),P("T","z.txt"));Did("rename",P("T","a.txt"),P("T","z.txt"));
        Directory.Move(P("T"),P("U"));Did("rename",P("T"),P("U"));
        File.Copy(P("b.txt"),P("b2.txt"));Did("copy",P("b.txt"),P("b2.txt"));
        File.Delete(P("c.txt"));Did("recycle",P("c.txt"),P("c.txt"));
        made.Add(new("cells",P("Budget.xlsx"),"Sheet1!B2:B9",was,now));made.Add(new("table",P("Budget.xlsx"),"Sheet1!A1:B9"));
        DirectTurns.Raise(new("tidy up",[],made.ToArray(),true,""));
        var job=UndoLog.Newest().Job!;
        check(job.Steps.Length==8 && job.Title=="tidy up","a File Explorer and Excel job joins the request");
        check(UndoRequest.Cannot(job.Steps)=="I can’t put back: made Sheet1!A1:B9 a table in Budget.xlsx (the cells themselves are as they were), deleted c.txt (it is in the Recycle Bin).","it says what stays: "+UndoRequest.Cannot(job.Steps));
        var r=await undo();
        check(r.Left.Count==0 && r.Done.Count==6 && tree()=="a.txt b.txt","files that moved twice go all the way back");
        check(DirectTurns.Put.Single() is {To:"Sheet1!B2:B9"} put && put.Before==was,"cells go back through Excel");
        UndoLog.Begin("x");DirectTurns.Raise(new("x",[],[new("clear","Budget.xlsx","S!A1",was,now)],false,""));DirectTurns.Answer="you changed those cells since";
        check((await undo()).Left.Single().Why=="you changed those cells since","cells changed since stay");
        fresh();UndoLog.Begin("x");made.Clear();File.Copy(P("a.txt"),P("a2.txt"));Did("copy",P("a.txt"),P("a2.txt"));File.AppendAllText(P("a2.txt"),"mine");File.Copy(P("b.txt"),P("b2.txt"));made.Add(new("copy",P("b.txt"),P("b2.txt")));
        DirectTurns.Raise(new("x",[],made.ToArray(),false,""));r=await undo();
        check(r.Done.Count==0 && File.Exists(P("a2.txt")) && File.Exists(P("b2.txt")),"a copy edited during the job stays, and so does one without a stamp");
        // A folder moved to another drive: the copy is the only one outside the Recycle Bin.
        fresh();UndoLog.Begin("x");Directory.CreateDirectory(P("Trip"));DirectTurns.Raise(new("x",[],[new("move-drive",P("Gone","Trip"),P("Trip")),new("sort","Budget.xlsx","S!A2:B9",was,now)],false,""));DirectTurns.Answer=null;
        var steps=UndoLog.Newest().Job!.Steps;r=await undo();
        check(Directory.Exists(P("Trip")) && r.Done.Count==1 && UndoRequest.Cannot(steps).Contains("the original is in the Recycle Bin"),"a folder moved to another drive stays: "+UndoRequest.Cannot(steps));
        check(UndoRequest.Report(r,"").Contains("not the cell colors"),"undoing a sort says what it leaves: "+UndoRequest.Report(r,""));
        // Word and PowerPoint bring their own way back.
        fresh();UndoLog.Begin("x");var went=new List<string>();
        JobChange Doc(string did,Func<string?>? back,string why="")=>new("office","Letter.docx",did){Undo=new(did,back,why)};
        DirectTurns.Raise(new("x",[],[Doc("first",()=>{went.Add("first");return null;}),Doc("second",()=>{went.Add("second");return null;}),Doc("saved it as a PDF",null,"delete the PDF yourself")],false,""));
        steps=UndoLog.Newest().Job!.Steps;r=await undo();
        check(string.Join(" ",went)=="second first" && r.Done.Count==2 && UndoRequest.Cannot(steps).Contains("delete the PDF yourself"),"changes in a document go back, newest first: "+string.Join(" ",went));
        return 0;
    }
}
namespace DrewOrbit{
    internal sealed record JobItem;
    internal sealed record JobChange(string Kind,string From,string To,string[][]? Before=null,string[][]? After=null,string? Stamp=null){internal OfficeUndo? Undo{get;init;}}
    internal sealed record OfficeUndo(string Did,Func<string?>? Back=null,string Why="");
    internal sealed record JobReport(string Asked,JobItem[] Items,JobChange[] Changes,bool Stopped,string Text){internal bool Lasts=>false;}
    internal static class DirectTurns{
        internal static event Action<JobReport>? Finished;internal static Func<string,string?>? StampOf;
        internal static readonly List<JobChange> Put=new();internal static string? Answer;
        internal static void Raise(JobReport r)=>Finished?.Invoke(r);
        internal static Task<string?> PutBack(JobChange c,CancellationToken t){if(Answer==null)Put.Add(c);return Task.FromResult(Answer);}
        internal static Task<string?> Office(Func<string?> back,CancellationToken t)=>Task.FromResult(back());
    }
}
