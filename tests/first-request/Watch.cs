using System.IO;
using System.Diagnostics;
using System.Diagnostics.Eventing.Reader;
using System.Globalization;
using System.Runtime.InteropServices;
using DrewOrbit;

// Looks twice a second whether the test may go on. Every reading that is missing counts as no.
sealed class Watch(Func<int> ours,bool processor,string? pretend,int coolSeconds):IDisposable{
    internal const int StartBelow=65,StopAt=78; // Degrees. A laptop card slows down at about 87.
    const int NeedCardMiB=7000,NeedMemoryMiB=6000,Busy=25;
    [DllImport("shell32.dll")] static extern int SHQueryUserNotificationState(out int state);
    [StructLayout(LayoutKind.Sequential)] struct Power{public byte Plugged,Flag,Percent,Saver;public int Left,Full;}
    [DllImport("kernel32.dll")] static extern bool GetSystemPowerStatus(out Power power);

    internal event Action<string>? Stopped;
    readonly DateTime began=DateTime.UtcNow;
    readonly CardUse use=new();
    Process? reader;
    volatile Reading? last;
    int hottest=-1,done;
    long started;
    Thread? thread;
    sealed record Reading(int Heat,int Load,int Free,long At);

    // ---- before
    internal async Task<string?> MayStart(){
        if(Engines().Length>0)return "an AI engine is already running. Quit Godview first (it is never closed from here).";
        if(EngineRest.FreeMemoryMiB() is not >=NeedMemoryMiB)return "less than 6 GB of memory is free.";
        if(!processor || pretend!=null){
            if(!Read())return "nvidia-smi isn't here, so nobody would watch the temperature.";
            for(int i=0;i<100 && last==null;i++)await Task.Delay(100);
            if(last==null)return "the graphics card gives no readings.";
        }
        if(DriverErrors(DateTime.UtcNow.AddDays(-1)) is not int errors)return "the list of driver errors can't be read.";
        if(!processor && (errors>0 || GraphicsPaused()))return "the graphics driver had a problem in the last 24 hours.";
        use.Look();await Task.Delay(1500);
        if(Now(false) is string no)return no;
        if(last is {Free:<NeedCardMiB} && !processor)return $"only {last.Free} MB is free on the graphics card, and {NeedCardMiB} is needed.";
        // The part before this one warmed the card up.
        for(int i=0;last is {Heat:>StartBelow};i++){
            if(i>=coolSeconds)return $"the graphics card is at {last.Heat} degrees and doesn't cool down.";
            await Task.Delay(1000);
        }
        return null;
    }
    static bool GraphicsPaused(){GraphicsGuard.Started.Wait(4000);return GraphicsGuard.Paused;}

    // ---- during
    internal void Begin(){
        started=Environment.TickCount64;
        thread=new Thread(()=>{
            int others=0,busy=0;long log=0;
            while(Volatile.Read(ref done)==0){
                Thread.Sleep(500);
                string? why=Now(true);
                int mine=ours();
                // Looking for the card starts an engine for a moment too, so only one that stays counts.
                others=Engines().Any(id=>id!=mine)?others+1:0;
                if(others>=16)why??="another AI engine started.";
                if(use.Look() is {} card){busy=card.Others*100>=Busy?busy+1:0;if(busy>=4)why??="another program is using the graphics card.";}
                if(Environment.TickCount64-log>2000){
                    log=Environment.TickCount64;
                    if(DriverErrors(began) is not 0)why??="the graphics driver reported a problem.";
                }
                if(Environment.TickCount64-started>(processor?300_000:120_000))why??="this part took too long.";
                if(why!=null && Interlocked.Exchange(ref done,1)==0)Stopped?.Invoke(why);
            }
        }){IsBackground=true,Name="watch",Priority=ThreadPriority.AboveNormal};
        thread.Start();
    }
    internal void End(){if(Interlocked.Exchange(ref done,1)==0)thread?.Join(3000);else Thread.Sleep(-1);} // Being stopped already.

    string? Now(bool heat){
        if(SHQueryUserNotificationState(out int state)==0 && state is 2 or 3 or 4)return "a game, a film or a presentation fills a screen.";
        // Windows doesn't call every game full screen. Godview's own look at the windows finds those without a border too.
        try{if(Desktop.FullScreens([..System.Windows.Forms.Screen.AllScreens.Select(s=>s.Bounds)]).Length>0)return "a game, a film or a presentation fills a screen.";}
        catch(Exception e)when(e is InvalidOperationException or System.ComponentModel.Win32Exception){return "the windows can't be looked at.";}
        if(!processor && (!GetSystemPowerStatus(out var power) || power.Plugged!=1))return "the PC runs on its battery.";
        if(processor && pretend==null)return null;
        if(last is not {} now || Environment.TickCount64-now.At>4000)return "the graphics card gives no readings any more.";
        return heat && now.Heat>=StopAt?$"the graphics card is at {now.Heat} degrees.":null;
    }
    internal int[] Engines(){
        var all=Process.GetProcessesByName("llama-server");
        try{return [..all.Select(p=>p.Id)];}finally{foreach(var p in all)p.Dispose();}
    }
    // Only how many. No text of them is read. The same events that Godview itself listens to.
    static int? DriverErrors(DateTime since){
        try{
            string from=since.ToString("yyyy-MM-ddTHH:mm:ss.fffZ",CultureInfo.InvariantCulture);
            var query=new EventLogQuery("System",PathType.LogName,$"*[System[((Provider[@Name='nvlddmkm'] and (Level=1 or Level=2)) or (Provider[@Name='Display'] and EventID=4101)) and TimeCreated[@SystemTime>='{from}']]]");
            using var log=new EventLogReader(query);int count=0;
            while(count<100 && log.ReadEvent() is {} one){one.Dispose();count++;}
            return count;
        }catch(Exception e)when(e is EventLogException or UnauthorizedAccessException){return null;}
    }

    // ---- readings of the card, from the program that comes with its driver
    bool Read(){
        string file=pretend!=null?Environment.ProcessPath!:Path.Combine(Environment.SystemDirectory,"nvidia-smi.exe");
        if(!File.Exists(file))return false;
        var info=new ProcessStartInfo(file){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true};
        foreach(string word in pretend!=null?new[]{"--pretend-card",pretend}:["--query-gpu=temperature.gpu,utilization.gpu,memory.free","--format=csv,noheader,nounits","-lms","500"])info.ArgumentList.Add(word);
        reader=Process.Start(info)!;EngineJob.Bind(reader);
        reader.OutputDataReceived+=(_,e)=>{
            var part=(e.Data??"").Split(',',StringSplitOptions.TrimEntries);
            if(part.Length<3 || !int.TryParse(part[0],out int heat) || !int.TryParse(part[2],out int free))return;
            int.TryParse(part[1],out int load);
            hottest=Math.Max(hottest,heat);last=new(heat,load,free,Environment.TickCount64);
        };
        reader.BeginOutputReadLine();
        return true;
    }
    // "50*20,90": fifty degrees for ten seconds, then ninety once, then nothing any more.
    internal static void Pretend(string lines){
        foreach(string one in lines.Split(',')){
            var part=one.Split('*');
            for(int i=part.Length>1?int.Parse(part[1]):1;i>0;i--){Console.WriteLine(part[0]+", 5, 14000");Thread.Sleep(500);}
        }
    }
    internal string Seen()=>hottest<0?"SEEN\tno graphics card":$"SEEN\thottest {hottest} degrees";
    public void Dispose(){
        use.Dispose();
        try{if(reader is {HasExited:false})reader.Kill();}catch(InvalidOperationException){}
        reader?.Dispose();
    }
}
