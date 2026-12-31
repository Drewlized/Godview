using System;
using System.Linq;

namespace DrewOrbit;

/// <summary>One step in Word or PowerPoint, as the person said it. Reading the words looks at nothing and changes nothing.</summary>
internal abstract record OfficeJob
{
    internal abstract FrontApp App{get;}
    /// <summary>It only answers or shows something, so "Word count?" is no request to change anything.</summary>
    internal virtual bool OnlyReads=>false;
    /// <summary>It ends with the person's own text. Nothing that follows may be split off, because it could belong to that text.</summary>
    internal virtual bool EndsInText=>false;
    /// <summary>A name that is given to something new. When it ends in a later time, it needs a question first.</summary>
    internal virtual string Name=>"";
}
/// <summary>Plans one step after a look at the real document. The plan asks before it deletes or overwrites.</summary>
internal interface IOfficeJobs
{
    DirectStep Prepare(OfficeJob job);
    /// <summary>Why there is nothing to work with, or null. New says that the program is there and only has nothing open.</summary>
    (string Why,bool New)? Missing()=>null;
    /// <summary>The window of an open document by its name, or 0.</summary>
    nint WindowOf(string name)=>0;
}
/// <summary>A picture that goes into a document or on a slide. Make writes it to a file of its own, which Use takes away again.</summary>
internal sealed record Drawing(string What,string Alt,Func<string> Make)
{
    internal T Use<T>(Func<string,T> put)
    {
        string path=Make();
        try{return put(path);}finally{try{System.IO.File.Delete(path);}catch(Exception e)when(e is System.IO.IOException or UnauthorizedAccessException){}}
    }
}
/// <summary>Cells that go into a document or on a slide as a table. What is how the person knows them.</summary>
internal sealed record Sheetful(string What,string[][] Cells,bool Titled)
{
    internal int Rows=>Cells.Length;
    internal int Cols=>Cells[0].Length;
    /// <summary>One line in each cell. Marks that a document uses for itself would break its table.</summary>
    internal static string Plain(string s)=>System.Text.RegularExpressions.Regex.Replace(string.Concat(s.Select(c=>char.IsControl(c) || c is '\u2028' or '\u2029' or WordText.Blank?' ':c))," {2,}"," ").Trim();
}


/// <summary>What the readers and planners of the programs share.</summary>
internal static partial class Office
{
    /// <summary>LibreOffice has run on real Windows and is on. Microsoft's programs have not, so they have a box of their own in Settings.</summary>
    internal static bool Libre=Environment.GetEnvironmentVariable("ORBIT_OFFICE")!="0",Microsoft=Environment.GetEnvironmentVariable("ORBIT_OFFICE")=="1";
    /// <summary>Google Sheets in the browser. Off until it has been tried by a person in a real one.</summary>
    internal static bool Google=Environment.GetEnvironmentVariable("ORBIT_GOOGLE")=="1";
    internal static bool On{get=>Libre || Microsoft;set=>Libre=Microsoft=value;}
    internal static OfficeJob? Read(string cmd,FrontApp front)=>!On?null:
        WordRequest.Read(cmd,front) as OfficeJob??SlideRequest.Read(cmd,front) as OfficeJob;
    /// <summary>One change, or a few that belong together. The act does the work and gives the change for the undo list.</summary>
    internal static (JobReport Report,Exception? Stop) Simple(string asked,Action gate,string name,Func<(string Said,JobChange? Change)> act)
    {
        var run=new JobRun(asked,gate);string said="";
        if(run.Next(name))
            try{var (text,change)=act();said=text;run.Done(name,change);}
            catch(ChangedAnyway e){run.Failed(name,e.Message,new("office",name,"",null){Undo=new("changed "+name,Why:"use Undo in the program itself")});}
            catch(InvalidOperationException e){run.Failed(name,e.Message);}
        return (run.Report(r=>r.Stopped?"Stopped. Nothing was changed.":r.Failed>0?r.Items[0].Why:said),run.Reason);
    }
    /// <summary>A new file goes back to the Recycle Bin, as long as nobody changed it. One that was replaced is gone.</summary>
    internal static JobChange Written(string from,string path,bool replaced)=>replaced?Change(from,path,new("replaced "+ExplorerJobs.Show(path),Why:"the old file is gone")):new("made",from,path);
    /// <summary>A PDF in a folder that was named. It never replaces a file without a question, also when one appears at the last moment.</summary>
    internal static DirectStep PdfTo(string folder,string called,string from,string program,Func<string,string?> stamp,Action<string,bool> write)
    {
        string bare=System.Text.RegularExpressions.Regex.Replace(called.Trim(),@"\.(?:pdf|docx?|odt|rtf|pptx?|odp|xlsx?|xlsm|ods|csv|txt)$","",System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        if(ExplorerRequest.BadName(bare) is {} bad)return DirectStep.Say(bad);
        if(!System.IO.Directory.Exists(folder))return DirectStep.Say("I couldn’t find that folder.");
        if(ExplorerJobs.Barred(folder) is {} why)return DirectStep.Say($"I didn’t use {ExplorerJobs.Show(folder)} because {why}.");
        string path=System.IO.Path.Combine(folder,bare+".pdf"),name=ExcelJobs.Quote(bare+".pdf"),where=ExplorerJobs.Show(folder);
        string? there=stamp(path);
        return new(){Question=there==null?null:$"There is already a file called {name} in {where}. Replace it with a new PDF? The old one can’t be brought back.",Summary=$"Save a PDF called {name} in {where}?",Button=there==null?"Save":"Replace",
            Run=gate=>Simple("save a PDF",gate,name,()=>{
                if(stamp(path)!=there)throw new InvalidOperationException($"The file {name} changed after I looked, so I left it alone.");
                write(path,there!=null);
                if(stamp(path) is not {} made || made==there)throw new InvalidOperationException($"{program} didn’t write the PDF. If the old one is open in another program, close it first.");
                return ($"Saved {name} in {where}.",Written(from,path,there!=null));
            })};
    }
    /// <summary>A change for the undo list. From is the document or slide show, To is the place in it.</summary>
    internal static JobChange Change(string from,string to,OfficeUndo undo)=>new("office",from,to){Undo=undo};
}
