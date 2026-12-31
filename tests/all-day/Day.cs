using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using AllDay;
using NAudio.Wave;
using Forms=System.Windows.Forms;

namespace DrewOrbit;

// Compiled only into the temporary copy made by AllDay.ps1: what stands in for the microphone, the speech
// models and the model files, the window that is read, and the program that starts and watches it all.
internal static partial class Day{
    static readonly string[] args=Environment.GetCommandLineArgs();
    static string Arg(int n)=>Array.IndexOf(args,"--all-day-app") is var i and >=0?args[i+n]:"";
    internal static readonly bool On=Arg(1)!="",Hidden=Arg(4)=="hidden";
    internal static double Minutes=>double.Parse(Arg(1),System.Globalization.CultureInfo.InvariantCulture);
    internal static int Seed=>int.Parse(Arg(2));
    internal static int Part=>int.Parse(Arg(3));

    // True when this start of the program is not the app itself.
    internal static bool Took(string[] a){
        if(a.Contains("--all-day-window")){Window();return true;}
        if(a.Contains("--all-day-film")){Film();return true;}
        if(Array.IndexOf(a,"--all-day-control") is var i and >=0){Environment.ExitCode=Control(a[i+1],a[i+2],a[i+3],a[i+4]);return true;}
        if(On)PrepareModels();
        return false;
    }

    // Model files.
    internal const long ModelBytes=4096;
    internal static readonly HashSet<string> Models=["model-2B.gguf","vision-2B.gguf","model-4B.gguf","vision-4B.gguf"];
    static byte[] Model(string name){var data=new byte[ModelBytes];"GGUF"u8.CopyTo(data);Encoding.ASCII.GetBytes(name).CopyTo(data,8);return data;}
    internal static Dictionary<string,(string hash,string url)> Pinned()=>Models.ToDictionary(n=>n,n=>(Convert.ToHexString(SHA256.HashData(Model(n))).ToLowerInvariant(),"https://example.invalid/"+n));
    static void PrepareModels(){
        string engine=Path.Combine(AppContext.BaseDirectory,"engine");
        foreach(string name in Models)File.WriteAllBytes(Path.Combine(engine,name),Model(name));
        StandIn.Dir=Environment.GetEnvironmentVariable("STAND_DIR")!;StandIn.Behave("ok");
    }

    // The clock of the graphics pause.
    internal sealed class Clock:TimeProvider{internal TimeSpan Ahead;public override DateTimeOffset GetUtcNow()=>base.GetUtcNow()+Ahead;}
    internal static readonly Clock Time=new();
    internal static void Later(TimeSpan by){Time.Ahead+=by;GraphicsGuard.pause.Report([]);}

    // Effects.
    internal static int Acts;
    internal static string Acted="";
    internal static void Act(string what){Acted=what;Interlocked.Increment(ref Acts);}
    internal static Process NoStart(object info){
        // A web page is as good as opened.
        if(info is ProcessStartInfo{FileName:var page} && page.StartsWith("http")){Act("site:"+page);return null!;}
        throw new InvalidOperationException("The all-day test starts no program: "+info);
    }

    // Speech. The microphone is louder while words are left, and the recognizer hears the made-up sentence.
    internal static volatile string Sentence="";
    internal static int Loud,Decoding,Endings;
    internal static long EndedAt;
    internal static volatile bool Unplug;
    internal static void Say(string words){Sentence=words;Volatile.Write(ref Loud,Math.Max(16,words.Split(' ').Length*4));}
    internal static async Task<string> Decode(CancellationToken token){
        Interlocked.Increment(ref Decoding);
        try{string said=Sentence;await Task.Delay(10,token);return said.Length==0?"":char.ToUpperInvariant(said[0])+said[1..]+".";}
        finally{Interlocked.Decrement(ref Decoding);}
    }
    internal readonly record struct Segment(TimeSpan Start,TimeSpan End);
    internal static IEnumerable<Segment> Speech(ReadOnlySpan<float> data){
        int first=-1,last=0;
        for(int i=0;i<data.Length;i++)if(Math.Abs(data[i])>.03f){if(first<0)first=i;last=i;}
        return first<0?[]:[new(TimeSpan.FromSeconds(first/16000d),TimeSpan.FromSeconds(last/16000d))];
    }

    // The window that is read and clicked. It is a program of its own, because Godview never reads itself.
    static void Window(){
        using var form=new Forms.Form{Text="Garden notes",StartPosition=Forms.FormStartPosition.Manual,Location=new(90,120),ClientSize=new(620,430)};
        void Add(Forms.Control c,int x,int y,int w,int h){c.SetBounds(x,y,w,h);form.Controls.Add(c);}
        int y=16;
        foreach(string name in new[]{"Blue","Green","Orange"}){
            var b=new Forms.Button{Text=name};b.Click+=(_,_)=>Console.WriteLine("clicked "+name);Add(b,16,y,150,38);y+=48;
        }
        Add(new Forms.CheckBox{Text="Night light"},16,y,150,30);
        var list=new Forms.ListBox();list.SelectedIndexChanged+=(_,_)=>Console.WriteLine("chose "+list.SelectedItem);list.Items.AddRange([..Enumerable.Range(1,12).Select(i=>"Row "+i)]);Add(list,16,y+44,150,200);
        Add(new Forms.TextBox{Multiline=true,ReadOnly=true,Text="The garden has twelve rows. Water them on Monday. The gate is painted green."},184,16,420,396);
        form.Shown+=(_,_)=>{form.Activate();Console.WriteLine("window "+form.Handle);};
        // It must not stay behind when the app dies.
        int parent=int.Parse(args[^1]);var watch=new Forms.Timer{Interval=1000};
        watch.Tick+=(_,_)=>{try{using var p=Process.GetProcessById(parent);}catch(ArgumentException){form.Close();}};watch.Start();
        Forms.Application.Run(form);
    }
    // A film or game: one window over the whole display.
    static void Film(){
        using var form=new Forms.Form{Text="Film",FormBorderStyle=Forms.FormBorderStyle.None,StartPosition=Forms.FormStartPosition.Manual,Bounds=Forms.Screen.PrimaryScreen!.Bounds,BackColor=System.Drawing.Color.DarkSlateBlue};
        form.Shown+=(_,_)=>form.Activate();
        int parent=int.Parse(args[^1]);var watch=new Forms.Timer{Interval=1000};
        watch.Tick+=(_,_)=>{try{using var p=Process.GetProcessById(parent);}catch(ArgumentException){form.Close();}};watch.Start();
        Forms.Application.Run(form);
    }
    internal static Process OpenFilm()=>Process.Start(new ProcessStartInfo(Environment.ProcessPath!,["--all-day-film",Environment.ProcessId.ToString()]){UseShellExecute=false})!;
    internal static nint WindowHandle;
    internal static int Clicks;
    internal static Process OpenWindow(){
        var p=Process.Start(new ProcessStartInfo(Environment.ProcessPath!,["--all-day-window",Environment.ProcessId.ToString()]){UseShellExecute=false,RedirectStandardOutput=true})!;
        p.OutputDataReceived+=(_,e)=>{
            if(e.Data?.StartsWith("window ")==true)WindowHandle=nint.Parse(e.Data[7..]);
            if(e.Data?.StartsWith("chose ")==true)Row=e.Data[6..];
            if(e.Data?.StartsWith("clicked ")==true)Interlocked.Increment(ref Clicks);
        };
        p.BeginOutputReadLine();return p;
    }

    // Starts the app, on a hidden desktop when asked, and prints its log while it runs.
    static int Control(string minutes,string seed,string part,string where){
        Environment.SetEnvironmentVariable("STAND_DIR",Environment.CurrentDirectory);
        const string log="all-day.txt";File.WriteAllText(log,"");
        if(part=="3"){
            // Settings and temporary files share the small disk. The internet is behind a door that the day can close.
            Environment.SetEnvironmentVariable("TEMP",Directory.CreateDirectory("profile/Temp").FullName);Environment.SetEnvironmentVariable("TMP",Path.GetFullPath("profile/Temp"));
            var free=new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback,0);free.Start();int port=((System.Net.IPEndPoint)free.LocalEndpoint).Port;free.Stop();
            Environment.SetEnvironmentVariable("ALL_DAY_PROXY",port.ToString());Environment.SetEnvironmentVariable("HTTPS_PROXY","http://127.0.0.1:"+port);Environment.SetEnvironmentVariable("HTTP_PROXY","http://127.0.0.1:"+port);
        }
        nint desktop=0;string? name=null;
        if(where=="hidden"){
            name="AllDay"+Guid.NewGuid().ToString("N");desktop=CreateDesktop(name,0,0,0,0x10000000,0);
            if(desktop==0)throw new Win32Exception();
        }
        var startup=new Startup{Size=Marshal.SizeOf<Startup>(),Desktop=name};
        if(!CreateProcess(Environment.ProcessPath!,new StringBuilder($"\"{Environment.ProcessPath}\" --all-day-app {minutes} {seed} {part} {where}"),0,0,false,0,0,Environment.CurrentDirectory,ref startup,out var made))throw new Win32Exception();
        CloseHandle(made.Thread);
        using var app=Process.GetProcessById(made.Id);
        long shown=0;var quiet=Stopwatch.StartNew();
        void Print(){
            using var file=new FileStream(log,FileMode.Open,FileAccess.Read,FileShare.ReadWrite);
            if(file.Length<=shown)return;
            file.Position=shown;var data=new byte[file.Length-shown];int n=file.ReadAtLeast(data,data.Length,false);
            int whole=Array.LastIndexOf(data,(byte)'\n',n-1)+1;if(whole==0)return;
            Console.Write(Encoding.UTF8.GetString(data,0,whole));Console.Out.Flush();shown+=whole;quiet.Restart();
        }
        var limit=Stopwatch.StartNew();double most=double.Parse(minutes,System.Globalization.CultureInfo.InvariantCulture)*(part=="3"?1.4:1)+6;
        while(!app.WaitForExit(500)){
            Print();
            if(quiet.Elapsed.TotalMinutes<5 && limit.Elapsed.TotalMinutes<most)continue;
            Console.WriteLine("FAIL the app was still open "+(quiet.Elapsed.TotalMinutes>=5?"but wrote nothing for 5 minutes":"after its time"));
            app.Kill(true);app.WaitForExit(10_000);CloseHandle(made.Handle);return 3;
        }
        Print();
        GetExitCodeProcess(made.Handle,out int code);CloseHandle(made.Handle);
        if(desktop!=0)CloseDesktop(desktop);
        if(!File.ReadAllText(log).Contains("END OF THE DAY")){Console.WriteLine($"FAIL the app ended early with code {code}");return code==0?3:code;}
        return code;
    }
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)] struct Startup{
        public int Size;public string? Reserved,Desktop,Title;public int X,Y,Width,Height,Columns,Rows,Fill,Flags;public short Show,Bytes;public nint Extra,In,Out,Error;
    }
    [StructLayout(LayoutKind.Sequential)] struct Made{public nint Handle,Thread;public int Id,ThreadId;}
    [DllImport("user32.dll",CharSet=CharSet.Unicode,SetLastError=true)] static extern nint CreateDesktop(string name,nint device,nint mode,uint flags,uint access,nint security);
    [DllImport("user32.dll")] static extern bool CloseDesktop(nint desktop);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)] static extern bool CreateProcess(string exe,StringBuilder command,nint process,nint thread,bool inherit,uint flags,nint environment,string folder,ref Startup startup,out Made made);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(nint handle);
    [DllImport("kernel32.dll")] static extern bool GetExitCodeProcess(nint process,out int code);
}

// Same surface as WaveInEvent, without a device. Its sound runs eight times faster than real time.
internal sealed class DayMic:IDisposable{
    internal static int Starts,Open,Number;
    const int Faster=8;
    public int DeviceNumber{get;set;}
    public WaveFormat WaveFormat{get;set;}=new(16000,16,1);
    public int BufferMilliseconds{get;set;}=32;
    public int NumberOfBuffers{get;set;}
    public event EventHandler<WaveInEventArgs>? DataAvailable;
    public event EventHandler<StoppedEventArgs>? RecordingStopped;
    volatile bool running;
    public void StartRecording(){
        if(Day.NoMic)throw new NAudio.MmException(NAudio.MmResult.BadDeviceId,"waveInOpen");
        running=true;Number=DeviceNumber;Interlocked.Increment(ref Open);Interlocked.Increment(ref Starts);
        new Thread(()=>{
            Exception? error=null;var clock=Stopwatch.StartNew();long sent=0,sample=0;
            int channels=WaveFormat.Channels,frames=WaveFormat.SampleRate*BufferMilliseconds/1000;
            while(running){
                if(Day.Unplug){Day.Unplug=false;error=new IOException("The made-up microphone was unplugged.");break;}
                long due=clock.ElapsedMilliseconds*Faster/BufferMilliseconds;
                // After a slow moment, go on from now. A real microphone does not catch up either.
                if(due-sent>12)sent=due-12;
                for(;sent<due && running;sent++){
                    bool loud=Volatile.Read(ref Day.Loud)>0 && Interlocked.Decrement(ref Day.Loud)>=0;
                    var data=new byte[frames*channels*2];
                    for(int i=0;i<frames;i++,sample++){
                        double t=2*Math.PI*sample/WaveFormat.SampleRate;
                        short v=(short)(loud?5000*Math.Sin(180*t)+3500*Math.Sin(430*t):2*Math.Sin(300*t));
                        for(int c=0;c<channels;c++)BitConverter.TryWriteBytes(data.AsSpan((i*channels+c)*2),v);
                    }
                    DataAvailable?.Invoke(this,new(data,data.Length));
                }
                Thread.Sleep(8);
            }
            StopRecording();RecordingStopped?.Invoke(this,new(error));
        }){IsBackground=true,Name="made-up microphone"}.Start();
    }
    public void StopRecording(){if(!running)return;running=false;Interlocked.Decrement(ref Open);}
    public void Dispose()=>StopRecording();
}

// Same surface as the Sherpa recognizer, as far as Streaming.cs uses it.
internal sealed class DayRecognizer:IDisposable{
    internal readonly record struct Result(string Text);
    public DayRecognizer(){}
    public DayRecognizer(SherpaOnnx.OnlineRecognizerConfig config)=>throw new InvalidOperationException("The all-day test loads no speech model.");
    internal DayStream CreateStream()=>new();
    internal bool IsReady(DayStream s)=>s.Fresh;
    internal void Decode(DayStream s)=>s.Fresh=false;
    // One more word for about every four loud packets, as in real speech.
    internal Result GetResult(DayStream s)=>new(string.Join(' ',Day.Sentence.Split(' ').Take(s.Quiet>2?int.MaxValue:s.Loud/4)));
    internal bool IsEndpoint(DayStream s)=>s.Loud>0 && s.Quiet>=14;
    internal void Reset(DayStream s){s.Loud=s.Quiet=0;Interlocked.Exchange(ref Day.EndedAt,Stopwatch.GetTimestamp());Interlocked.Increment(ref Day.Endings);}
    public void Dispose(){}
}
internal sealed class DayStream:IDisposable{
    internal bool Fresh;internal int Loud,Quiet;
    internal void AcceptWaveform(int rate,float[] block){
        double square=0;foreach(float x in block)square+=x*x;
        if(Math.Sqrt(square/Math.Max(1,block.Length))>.02){Loud++;Quiet=0;}else if(Loud>0)Quiet++;
        Fresh=Loud>0;
    }
    public void Dispose(){}
}
