using System;
using System.Collections.Generic;
using System.Diagnostics.Eventing.Reader;
using System.Threading.Tasks;

namespace DrewOrbit;

// Listens for driver problems that Windows records, and pauses graphics work.
// It reads only which driver, when and how serious. Never a message or a name.
internal static class GraphicsGuard{
    const string Driver="(Provider[@Name='nvlddmkm'] and (Level=1 or Level=2)) or (Provider[@Name='Display'] and EventID=4101)";
    const string Shutdown="(Provider[@Name='Microsoft-Windows-Kernel-Power'] and EventID=41)";
    static readonly GraphicsPause pause=new(TimeProvider.System);
    static EventLogWatcher? watcher;
    static readonly Lazy<Task> started=new(()=>Task.WhenAny(Task.Run(Begin),Task.Delay(3000)));

    internal static event Action? Changed {add=>pause.Changed+=value;remove=>pause.Changed-=value;}
    // Completes once today's earlier problems are known, or after three seconds.
    internal static Task Started=>started.Value;
    internal static bool Paused=>pause.Paused;
    internal static string Notice=>$"{pause.Reason}, so I'm leaving the card alone until {pause.Until.ToLocalTime():t}.";
    internal static string AskAgain=>Notice+" Please ask again. I'll answer on the processor, which is slower.";
    internal static void EngineLost()=>pause.Report(GraphicsSign.EngineLost);
    // An error that means the driver was reset or removed under a drawing.
    internal static bool Lost(Exception error){
        if(unchecked((uint)error.HResult) is not (0x887A0005 or 0x887A0006 or 0x887A0007 or 0x887A0020))return false;
        pause.Report(GraphicsSign.DriverError);
        return true;
    }

    // Calls back at the next pause, or at once during one, until it is disposed.
    internal static IDisposable WhenPaused(Action stop){
        void Look(){if(Paused)stop();}
        Changed+=Look;Look();
        return new Ending(()=>Changed-=Look);
    }
    sealed class Ending(Action end):IDisposable{public void Dispose()=>end();}

    static void Begin(){
        try{
            // Pushed by Windows, so waiting costs nothing.
            watcher=new EventLogWatcher(new EventLogQuery("System",PathType.LogName,$"*[System[{Driver}]]"));
            watcher.EventRecordWritten+=(_,e)=>{using var record=e.EventRecord;if(record!=null)pause.Report(GraphicsSign.DriverError);};
            watcher.Enabled=true;
        }catch(Exception e)when(e is not OutOfMemoryException){System.Diagnostics.Debug.WriteLine(e);}
        try{
            var found=new List<(DateTimeOffset,GraphicsSign)>();
            var query=new EventLogQuery("System",PathType.LogName,$"*[System[({Driver} or {Shutdown}) and TimeCreated[timediff(@SystemTime) <= 86400000]]]"){ReverseDirection=true};
            using var reader=new EventLogReader(query);
            while(found.Count<500 && reader.ReadEvent() is {} record)using(record)
                if(record.TimeCreated is DateTime at)found.Add((at,record.Id==41 && record.ProviderName!="nvlddmkm"?GraphicsSign.UnexpectedShutdown:GraphicsSign.DriverError));
            pause.Report(found);
        }catch(Exception e)when(e is not OutOfMemoryException){System.Diagnostics.Debug.WriteLine(e);}
    }
}
