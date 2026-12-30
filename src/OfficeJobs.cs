using System;
using System.Linq;

namespace DrewOrbit;

/// <summary>One step in Word, PowerPoint or Outlook, as the person said it. Reading the words looks at nothing and changes nothing.</summary>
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
/// <summary>Plans one step after a look at the real document. The plan asks before it deletes, overwrites or sends.</summary>
internal interface IOfficeJobs{DirectStep Prepare(OfficeJob job);}

/// <summary>
/// How a change goes back. Did is what the undo list says, such as "replaced 3 words in Letter.docx". Back runs on a
/// thread for Office and gives null when it worked, otherwise a plain reason. Without Back, Why says what the person can do.
/// Back must look first, and leave everything alone when the person changed it since.
/// </summary>
internal sealed record OfficeUndo(string Did,Func<string?>? Back=null,string Why="");

/// <summary>What the readers and planners of the three programs share.</summary>
internal static partial class Office
{
    /// <summary>Off until a PC with Office has proved it. ORBIT_OFFICE=1 switches it on.</summary>
    internal static bool On=Environment.GetEnvironmentVariable("ORBIT_OFFICE")=="1";
    internal static OfficeJob? Read(string cmd,FrontApp front,DateTime now)=>!On?null:
        WordRequest.Read(cmd,front) as OfficeJob??SlideRequest.Read(cmd,front) as OfficeJob??MailRequest.Read(cmd,front,now);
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
    /// <summary>A change for the undo list. From is the document, slide show or message, To is the place in it.</summary>
    internal static JobChange Change(string from,string to,OfficeUndo undo)=>new("office",from,to){Undo=undo};
}
