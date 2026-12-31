using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;
using NAudio.Wave;

namespace DrewOrbit;

// Compiled only into the copy made by patch/Program.cs. Says when each step of the start was reached, counted from the
// moment Windows started the program, does one first request, and closes the app.
internal static class StartSteps{
    static readonly string[] args=Environment.GetCommandLineArgs();
    static string Arg(int n)=>Array.IndexOf(args,"--start-steps") is var i and >=0 && i+n<args.Length?args[i+n]:"";
    // What the first request is: none, time, app, later (the app after a second and a half) or spoken.
    internal static readonly string First=Arg(1);
    static readonly string file=Arg(2);
    internal static readonly bool On=First!="",Quiet=Environment.GetEnvironmentVariable("STEPS_QUIET")=="1";
    internal static string? Models=>On?Environment.GetEnvironmentVariable("STEPS_MODELS"):null;
    static readonly DateTime began=Process.GetCurrentProcess().StartTime.ToUniversalTime();
    static readonly double offset=(DateTime.UtcNow-began).TotalMilliseconds;
    static readonly long zero=Stopwatch.GetTimestamp();
    internal static double Ms=>offset+Stopwatch.GetElapsedTime(zero).TotalMilliseconds;
    static readonly List<(double Ms,string What)> seen=[];
    static readonly List<(double Ms,double Took,string What)> work=[];
    internal static void At(string what){if(On)lock(seen)seen.Add((Ms,what));}
    internal static bool Once(string what){lock(seen){if(seen.Any(s=>s.What==what))return false;seen.Add((Ms,what));return true;}}
    internal static Process NoStart(object info)=>throw new InvalidOperationException("The start test starts no program: "+info);

    // True when this start of the program is not the app itself.
    internal static bool Took(string[] a){
        if(a.Contains("--install-speech")){Install().GetAwaiter().GetResult();return true;}
        if(a.Contains("--start-steps-control")){Environment.ExitCode=StartControl.Run();return true;}
        if(!On)return false;
        At("main: begins");
        AppPaths.UseIsolatedLocalDataRoot(Path.GetFullPath(Environment.GetEnvironmentVariable("STEPS_PROFILE")??"profile"));
        AppDomain.CurrentDomain.UnhandledException+=(_,e)=>{At("FAIL "+e.ExceptionObject.ToString()!.Split('\n')[0]);Write();};
        var hooks=Dispatcher.CurrentDispatcher.Hooks;var running=new Stack<double>();
        var method=typeof(DispatcherOperation).GetField("_method",BindingFlags.NonPublic|BindingFlags.Instance);
        hooks.OperationStarted+=(_,_)=>running.Push(Ms);
        hooks.OperationCompleted+=(_,e)=>{
            if(!running.TryPop(out double from) || Ms-from<15)return;
            var m=(method?.GetValue(e.Operation) as Delegate)?.Method;
            lock(seen)work.Add((from,Ms-from,(m==null?"?":m.DeclaringType?.Name+"."+m.Name)+" "+e.Operation.Priority));
        };
        return false;
    }
    static async Task Install(){
        foreach(string part in new[]{"vad","zipformer-en","parakeet"}){await ModelInstaller.InstallComponentAsync(part,null,CancellationToken.None);Console.WriteLine("installed "+part);}
        await ModelInstaller.InstallWhisperAsync("tiny.en",null,CancellationToken.None); // Without it, a click on the program waits for the setup and loads nothing.
    }
    // One write at the end, so that writing doesn't slow the start.
    internal static void Write(){
        lock(seen){
            string part=file+".part";
            File.WriteAllLines(part,seen.Select(s=>FormattableString.Invariant($"STEP {s.Ms:0} {s.What}")).Concat(work.Select(w=>FormattableString.Invariant($"WORK {w.Ms:0} {w.Took:0} {w.What}"))));
            File.Move(part,file,true);
        }
    }
}
public partial class Popup{
    async void StepsBegin(){
        if(!StartSteps.On)return;
        try{
            // After the picture is drawn, and again when a click would be answered.
            _=Dispatcher.BeginInvoke(DispatcherPriority.Loaded,()=>StartSteps.At("POINT window stands"));
            await Dispatcher.InvokeAsync(()=>StartSteps.At("POINT window answers"),DispatcherPriority.Input);
            if(StartSteps.First=="spoken"){
                await StepsUntil(()=>recognizer is {IsCompletedSuccessfully:true} && StepsMic.Opened);StartSteps.At("POINT hears");
                await StepsUntil(()=>PillText.Text.Contains("time",StringComparison.OrdinalIgnoreCase));StartSteps.At("POINT first words shown");
                await StepsUntil(()=>Answer.Text!="" && session==null);StartSteps.At("POINT first request done");
            }else{
                if(StartSteps.First is "time" or "app" or "later"){
                    if(StartSteps.First=="later")await Task.Delay(1500); // Nobody types faster.
                    Answer.Text="";StartSteps.At("request: asked");Run(StartSteps.First=="time"?"what time is it":"open notepad");
                    await StepsUntil(()=>Answer.Text!="" && session==null);StartSteps.At("POINT first request done");
                }
                await StepsUntil(()=>recognizer is {IsCompletedSuccessfully:true},speechSetupNeeded?0:15000);
                if(recognizer is {IsCompletedSuccessfully:true})StartSteps.At("POINT hears");
            }
            await Task.Delay(2500); // What still runs behind the start.
            StartSteps.At("answer: "+Answer.Text.Split('\n')[0]);
        }catch(Exception e){StartSteps.At("FAIL "+e.GetType().Name+": "+e.Message);}
        StartSteps.Write();Close();
    }
    async Task StepsUntil(Func<bool> done,int limit=30000){
        for(long end=Now+limit;Now<end;await Task.Delay(5))if(done())return;
        if(limit>0)StartSteps.At("FAIL waited "+limit/1000+" s, caption "+PillText.Text);
    }
}
// Same surface as WaveInEvent, without a device. It says one sentence a quarter of a second after it was opened,
// and is silent afterwards. Real time.
internal sealed class StepsMic:IDisposable{
    internal static volatile bool Opened;
    static short[] said=[];
    static bool played;
    public int DeviceNumber{get;set;}
    public WaveFormat WaveFormat{get;set;}=new(16000,16,1);
    public int BufferMilliseconds{get;set;}=32;
    public int NumberOfBuffers{get;set;}
    public event EventHandler<WaveInEventArgs>? DataAvailable;
    public event EventHandler<StoppedEventArgs>? RecordingStopped;
    volatile bool running;
    public void StartRecording(){
        running=true;StartSteps.At("microphone: open");
        if(!played && Environment.GetEnvironmentVariable("STEPS_WORDS") is {} wav){
            using var file=new WaveFileReader(wav);if(file.WaveFormat is not {SampleRate:16000,Channels:1,BitsPerSample:16})throw new InvalidDataException("16 kHz, mono, 16 bit");
            var bytes=new byte[file.Length];file.ReadExactly(bytes);said=new short[bytes.Length/2];Buffer.BlockCopy(bytes,0,said,0,bytes.Length);
        }
        played=true;Opened=true;
        new Thread(()=>{
            var clock=Stopwatch.StartNew();long sent=0,at=-4000;var noise=new Random(1);
            int channels=WaveFormat.Channels,frames=WaveFormat.SampleRate*BufferMilliseconds/1000,times=WaveFormat.SampleRate/16000;
            while(running){
                for(long due=clock.ElapsedMilliseconds/BufferMilliseconds;sent<due && running;sent++){
                    var data=new byte[frames*channels*2];
                    for(int i=0;i<frames;i++){
                        if(i%times==0)at++;
                        if(i%times==0 && at==said.Length)StartSteps.At("microphone: the sentence is over");
                        short v=(short)((at>=0 && at<said.Length?said[at]:0)+noise.Next(-6,7));
                        for(int c=0;c<channels;c++)BitConverter.TryWriteBytes(data.AsSpan((i*channels+c)*2),v);
                    }
                    DataAvailable?.Invoke(this,new(data,data.Length));
                }
                Thread.Sleep(4);
            }
            RecordingStopped?.Invoke(this,new(null));
        }){IsBackground=true,Name="made-up microphone"}.Start();
    }
    public void StopRecording()=>running=false;
    public void Dispose()=>StopRecording();
}
