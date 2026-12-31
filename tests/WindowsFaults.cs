using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Windows.Threading;
using Forms=System.Windows.Forms;

namespace DrewOrbit;

public static partial class Desktop{
    internal static bool FaultStandardUser(uint pid)=>StandardUser(pid);
    internal static Forms.Form FaultPlate(string text,string shape){
        var panel=Monitors()[0];var b=panel.Bounds;
        var mark=new Mark(panel,new Point(b.Left+b.Width/2,b.Top+b.Height/2),text,36,Color.Cyan,true,shape);
        return shape==""?new LabelPlate(mark):new Plate(mark);
    }
}
public partial class Popup{
    // The real Restore and Save against the disposable folder. The window is
    // never shown, so no hotkey, tray icon or model server starts.
    internal static T FaultSettings<T>(Func<Popup,T> use){
        fieldMode=true;
        var popup=new Popup();
        fieldMode=false;
        try{popup.Restore();popup.loaded=true;popup.RefreshSpeechStatus();return use(popup);}
        finally{popup.loaded=false;fieldMode=true;popup.voice.Dispose();popup.brain.Dispose();}
    }
    internal static string FaultFile=>PrefFile;
    internal bool FaultSave()=>Save();
    internal bool FaultNeedsSpeech=>speechSetupNeeded;
    internal bool FaultLoadFailed=>preferencesLoadFailed;
    internal double FaultRadius{get=>Radius.Value;set=>Radius.Value=value;}
}

internal static class WindowsFaults{
    [DllImport("user32.dll")]static extern IntPtr GetThreadDesktop(uint thread);
    [DllImport("kernel32.dll")]static extern uint GetCurrentThreadId();
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern bool GetUserObjectInformation(IntPtr handle,int index,StringBuilder name,int size,out int needed);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern nint FindWindow(string? type,string? title);
    [DllImport("user32.dll")]static extern uint GetGuiResources(nint process,uint kind);
    [DllImport("user32.dll")]static extern int GetWindowLong(nint h,int index);
    [DllImport("user32.dll")]static extern bool GetLayeredWindowAttributes(nint h,out uint key,out byte alpha,out uint flags);
    [DllImport("user32.dll")]static extern nint SendMessage(nint h,uint message,nint w,nint l);
    delegate bool Visit(nint h,nint data);
    [DllImport("user32.dll")]static extern bool EnumThreadWindows(uint thread,Visit visit,nint data);

    static readonly List<string> failures=new();
    static void Log(string text)=>File.AppendAllText("verification.txt",text+"\n");
    static void Check(bool ok,string what){Log((ok?"PASS ":"FAIL ")+what);if(!ok)failures.Add(what);}
    static void Pump(int ms=0){
        var frame=new DispatcherFrame();
        if(ms==0)Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ContextIdle,new Action(()=>frame.Continue=false));
        else{
            var timer=new DispatcherTimer(DispatcherPriority.ContextIdle){Interval=TimeSpan.FromMilliseconds(ms)};
            timer.Tick+=(_,_)=>{timer.Stop();frame.Continue=false;};timer.Start();
        }
        Dispatcher.PushFrame(frame);
    }

    [STAThread]
    static void Main(string[] args){
        string part=Environment.GetEnvironmentVariable("GODVIEW_FAULT_PART")??"quick";
        try{
            var name=new StringBuilder(256);
            if(!GetUserObjectInformation(GetThreadDesktop(GetCurrentThreadId()),2,name,512,out _) ||
                !name.ToString().StartsWith("OrbitFixture",StringComparison.Ordinal))throw new Exception("Private desktop required");
            AppPaths.UseIsolatedLocalDataRoot(Path.GetFullPath("ONLY-FIXTURE"));
            if(args.Contains("--game")){Game();return;}
            _=new System.Windows.Application{ShutdownMode=System.Windows.ShutdownMode.OnExplicitShutdown};
            if(part=="soak")Soak();
            else{Hooks();Microphones();Setup();Transparency();Adapters();Targets();FullScreen();}
            if(failures.Count>0)throw new Exception(failures.Count+" failed: "+string.Join("; ",failures));
            Log("PASS windows faults "+part);
        }catch(Exception e){Log("FAIL "+e);Environment.ExitCode=1;}
        Environment.Exit(Environment.ExitCode);
    }

    // 1. A global hook makes every key press and mouse move wait for this app.
    // Read the native imports of every managed file that ships with the app.
    static void Hooks(){
        var hooks=new List<string>();var raw=new List<string>();int files=0,imports=0;bool sendInput=false;
        foreach(var path in Directory.EnumerateFiles(AppContext.BaseDirectory,"*.dll")){
            using var file=File.OpenRead(path);using var pe=new PEReader(file);
            if(!pe.HasMetadata)continue;
            files++;var reader=pe.GetMetadataReader();
            foreach(var id in reader.MethodDefinitions){
                var import=reader.GetMethodDefinition(id).GetImport();
                if(import.Name.IsNil)continue;
                imports++;string call=reader.GetString(import.Name);
                sendInput|=call=="SendInput";
                if(call.StartsWith("SetWindowsHook",StringComparison.Ordinal)||call is "RegisterRawInputDevices" or "BlockInput")
                {
                    var owner=reader.GetTypeDefinition(reader.GetMethodDefinition(id).GetDeclaringType());var outer=owner.GetDeclaringType();
                    string where=(outer.IsNil?"":reader.GetString(reader.GetTypeDefinition(outer).Name)+".")+reader.GetString(owner.Name);
                    // Live mode listens for the person's own mouse while it holds the button. That reports a movement afterwards and holds nothing up.
                    if(call=="RegisterRawInputDevices" && Path.GetFileName(path)=="Godview.dll" && where.Contains("Mouse",StringComparison.Ordinal)){raw.Add(where);continue;}
                    hooks.Add(Path.GetFileName(path)+":"+where+":"+call);
                }
            }
        }
        Check(sendInput,$"import scan sees known calls ({imports} imports in {files} files)");
        Check(raw.Count<=1,"only the mouse takeover asks Windows for raw input: "+string.Join(", ",raw));
        Check(hooks.Count==0,"no global input hook, raw input registration or input block: "+string.Join(", ",hooks));
    }

    // 6. A tone through the real 48 kHz converter in capture-sized packets.
    static float[] Tone(double hz,double left,double right,int packet=1536,double seconds=1){
        int frames=(int)(48000*seconds);var pcm=new byte[frames*4];
        for(int i=0;i<frames;i++){
            double s=Math.Sin(2*Math.PI*hz*i/48000)*16384;
            BitConverter.TryWriteBytes(pcm.AsSpan(i*4),(short)Math.Round(s*left));
            BitConverter.TryWriteBytes(pcm.AsSpan(i*4+2),(short)Math.Round(s*right));
        }
        var converter=new Input48();var output=new List<float>();
        for(int i=0;i<pcm.Length;i+=packet*4)output.AddRange(converter.Convert(pcm.AsSpan(i,Math.Min(packet*4,pcm.Length-i)),1));
        return output.ToArray();
    }
    // Amplitude of one frequency, and everything else, after the filter settles.
    static (double Level,double Residue) Measure(float[] x,double hz){
        int start=3200,n=(x.Length-start)/1600*1600;double re=0,im=0,total=0;
        for(int i=0;i<n;i++){double v=x[start+i],a=2*Math.PI*hz*i/16000;re+=v*Math.Cos(a);im+=v*Math.Sin(a);total+=v*v;}
        double level=2*Math.Sqrt(re*re+im*im)/n;
        return(level,Math.Sqrt(Math.Max(0,total/n-level*level/2)));
    }
    static double Db(double ratio)=>20*Math.Log10(Math.Max(1e-9,ratio));
    static void Microphones(){
        foreach(int hz in new[]{200,1000,3000}){
            var (level,rest)=Measure(Tone(hz,1,1),hz);
            Check(Math.Abs(Db(level/.5))<1 && rest<.002,$"{hz} Hz tone, both channels: {Db(level/.5):0.00} dB, residue {rest:0.00000}");
        }
        foreach(int packet in new[]{1,7,480,1535,4800})
            Check(Tone(1000,1,1,packet).SequenceEqual(Tone(1000,1,1)),"packets of "+packet+" frames give identical samples");
        var alias=Measure(Tone(12000,1,1),4000);
        Check(Db(alias.Level/.5)<-40,$"12 kHz tone is not heard as 4 kHz: {Db(alias.Level/.5):0.0} dB");
        var one=Measure(Tone(1000,1,0),1000);
        Check(Math.Abs(Db(one.Level/.5)+6)<1,$"one live channel: {Db(one.Level/.5):0.0} dB");
        var opposite=Measure(Tone(1000,1,-1),1000);
        Check(Db(opposite.Level/.5)>-3,$"channels in opposite phase are still heard: {Db(opposite.Level/.5):0.0} dB");
        var uneven=Measure(Tone(1000,-.9,1),1000);
        Check(Db(uneven.Level/.5)>-3,$"unequal opposite channels are still heard: {Db(uneven.Level/.5):0.0} dB");
        foreach(int packet in new[]{1,7,480,1535,4800})
            Check(Tone(1000,1,-1,packet).SequenceEqual(Tone(1000,1,-1)),"opposite channels in packets of "+packet+" frames give identical samples");
        // Two capsules hear independent noise and a delayed voice. Averaging must stay in charge.
        var random=new Random(7);var noisy=new byte[48000*4*4];var expected=new Input48();var plain=new byte[noisy.Length];
        var voice=new double[48000*4];
        for(int i=0;i<voice.Length;i++)voice[i]=(1+Math.Sin(2*Math.PI*3*i/48000))*Enumerable.Range(1,12).Sum(h=>Math.Sin(2*Math.PI*137*h*i/48000+h*h)/h)*2500;
        for(int i=0;i<voice.Length;i++){
            short l=(short)(voice[i]+random.Next(-400,400)),r=(short)((i<8?0:voice[i-8])+random.Next(-400,400));
            BitConverter.TryWriteBytes(noisy.AsSpan(i*4),l);BitConverter.TryWriteBytes(noisy.AsSpan(i*4+2),r);
            short m=(short)Math.Round((l+r)/2d);
            BitConverter.TryWriteBytes(plain.AsSpan(i*4),m);BitConverter.TryWriteBytes(plain.AsSpan(i*4+2),m);
        }
        var actual=new Input48().Convert(noisy,1);var average=expected.Convert(plain,1);
        Check(actual.Zip(average).Max(p=>Math.Abs(p.First-p.Second))<.0001f,"an ordinary stereo microphone is still averaged");

        // The level check and voice enrollment open the microphone through this.
        var asked=new List<bool>();
        Check(MicFormat.Open(stereo=>{asked.Add(stereo);if(!stereo)throw new NAudio.MmException((NAudio.MmResult)32,"waveInOpen");return 5;})==5&&
            asked.SequenceEqual([false,true]),"a refused format selects 48 kHz stereo once");
        asked.Clear();bool final=false;
        try{MicFormat.Open<int>(stereo=>{asked.Add(stereo);throw new NAudio.MmException((NAudio.MmResult)4,"waveInOpen");});}catch(NAudio.MmException){final=true;}
        Check(final&&asked.Count==1,"a busy microphone is not opened a second way");
        var packetBytes=new byte[48000*4];
        for(int i=0;i<48000;i++){short v=(short)(16384*Math.Sin(2*Math.PI*1000*i/48000));BitConverter.TryWriteBytes(packetBytes.AsSpan(i*4),v);BitConverter.TryWriteBytes(packetBytes.AsSpan(i*4+2),v);}
        var checkedLevel=Measure(MicFormat.Samples(packetBytes,new Input48()).Select(v=>v/32768f).ToArray(),1000);
        Check(Math.Abs(Db(checkedLevel.Level/.5))<.2,$"level check reads the same tone at 48 kHz: {Db(checkedLevel.Level/.5):0.00} dB");
    }

    // 8. Finished, cancelled and interrupted setup, then the next start.
    static void Setup(){
        string prefs=Popup.FaultFile;
        Check(prefs.StartsWith(Path.GetFullPath("ONLY-FIXTURE"),StringComparison.Ordinal)&&!File.Exists(prefs),"disposable settings folder starts empty");
        Check(Popup.FaultSettings(p=>p.FaultNeedsSpeech&&!p.FaultLoadFailed&&p.FaultSave()),"first start asks for speech models and saves");
        Popup.FaultSettings(p=>{p.FaultRadius=17;return p.FaultSave();});
        Check(Popup.FaultSettings(p=>p.FaultRadius)==17,"a saved choice survives the next start");
        string before=File.ReadAllText(prefs);
        // A process that dies during a save leaves only its temporary file.
        File.WriteAllText(Path.Combine(Path.GetDirectoryName(prefs)!,".preferences.json.0.tmp"),before[..20]);
        Check(Popup.FaultSettings(p=>p.FaultRadius==17&&!p.FaultLoadFailed),"an interrupted save keeps the previous settings");
        File.WriteAllText(prefs,before[..20]);
        Check(Popup.FaultSettings(p=>p.FaultLoadFailed&&p.FaultSave())&&File.ReadAllText(prefs)==before[..20],"a damaged file is reported and not overwritten");
        File.WriteAllText(prefs,before);

        void State(string id,string value){
            string path=Path.Combine(ModelStore.Root,"InstallState",id+".json");
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);File.WriteAllText(path,JsonSerializer.Serialize(value));
        }
        State("vad","Cancelled");State("tiny.en","Pending");State("parakeet","Failed");
        ModelDownloads.Refresh();
        Check(ModelDownloads.Read("vad").Stage=="Cancelled"&&ModelDownloads.Read("tiny.en").Stage=="Interrupted"&&
            ModelDownloads.Read("parakeet").Stage=="Failed"&&!ModelDownloads.Busy,"cancelled, interrupted and failed setup are remembered and start nothing");
        Check(Popup.FaultSettings(p=>p.FaultNeedsSpeech),"unfinished setup is still offered");
        void Sized(string file,long bytes){
            string path=Path.Combine(ModelStore.ManagedVoiceRoot,file);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);using var f=File.Create(path);f.SetLength(bytes);
        }
        Sized("ggml-silero-v6.2.0.bin",ModelInstaller.ComponentBytes("vad"));
        Sized("ggml-tiny.en.bin",ModelInstaller.ComponentBytes("tiny.en"));
        foreach(var f in new[]{"encoder.int8.onnx","encoder.int8.weights","decoder.int8.onnx","joiner.int8.onnx","tokens.txt"})Sized("parakeet/"+f,1);
        foreach(var f in new[]{"encoder.int8.onnx","decoder.int8.onnx","joiner.onnx","tokens.txt"})Sized("stream/"+f,1);
        ModelDownloads.Refresh();
        for(int start=1;start<=3;start++)
            Check(!Popup.FaultSettings(p=>p.FaultNeedsSpeech),"finished setup is not offered again, start "+start);
        Check(ModelDownloads.Read("vad").Stage=="Installed","finished files win over an old cancelled state");
        Directory.Delete(ModelStore.ManagedVoiceRoot,true);
    }

    // 5. Tell every window of this process what Windows says after a display,
    // scale, theme or composition change, then look at its transparency.
    static readonly (uint Id,string Name)[] changes={(0x7E,"display"),(0x2E0,"scale"),(0x31E,"composition"),(0x31A,"theme"),(0x15,"colors"),(0x1A,"settings")};
    static void Announce(uint message){
        var all=new List<nint>();
        EnumThreadWindows(GetCurrentThreadId(),(h,_)=>{all.Add(h);return true;},0);
        nint area=Marshal.AllocHGlobal(16);
        try{
            foreach(var h in all){
                if(message==0x2E0){Marshal.Copy(new[]{100,100,500,400},0,area,4);SendMessage(h,message,144|144<<16,area);}
                else SendMessage(h,message,message==0x7E?32:0,message==0x7E?1080<<16|1920:0);
            }
        }finally{Marshal.FreeHGlobal(area);}
        Pump(30);
    }
    static bool Layered(nint h)=>(GetWindowLong(h,-20)&0x80000)!=0;
    // Windows reports key attributes only for a colour-keyed window. A window
    // drawn with its own alpha has none, and must not turn into the other kind.
    static bool Keyed(nint h)=>GetLayeredWindowAttributes(h,out uint key,out _,out uint flags)&&(flags&1)!=0&&key==0xFF00FF;
    static bool OwnAlpha(nint h)=>!GetLayeredWindowAttributes(h,out _,out _,out _);
    static Desktop.Board Board(){
        var area=new Rectangle(60,60,700,500);
        return new(0,area,"fixture",new object(),Enumerable.Range(1,24).Select(i=>new Desktop.Choice(i,"Item "+i,new Rectangle(80+i%6*100,90+i/6*90,60,30))).ToArray());
    }
    static void Transparency(){
        using(var image=LabelSurface.Render("Caption",18,Color.White,false,400,1))
            Check(image.GetPixel(0,0).A==0&&image.GetPixel(image.Width-1,image.Height-1).A==0&&image.GetPixel(image.Width/2,image.Height/2).A>200,"caption picture has clear corners");
        var edge=ListeningGlow.Surface(0,new Rectangle(0,0,800,400),true);
        edge.Measure(new(800,19));edge.Arrange(new(0,0,800,19));edge.UpdateLayout();
        var drawn=new System.Windows.Media.Imaging.RenderTargetBitmap(800,19,96,96,System.Windows.Media.PixelFormats.Pbgra32);drawn.Render(edge);
        var pixels=new byte[800*19*4];drawn.CopyPixels(pixels,3200,0);
        int Alpha(int y)=>pixels[(y*800+400)*4+3];
        Check(Alpha(0)>150&&Alpha(18)<12,$"edge light fades from {Alpha(0)} to {Alpha(18)} of 255");

        using var caption=new FollowCaption();using var guide=GuideOverlay.Create(new Rectangle(400,300,40,20),"Save")!;
        using var numbers=new NumberBoard(Board(),0);using var pointer=new OrbitPointer();using var glow=new ListeningGlow();
        void Show(){caption.Present("Listening",1,0);pointer.Track(new Point(300,300),true);glow.Sync(true,false);}
        nint[] Glow()=>System.Windows.Application.Current.Windows.Cast<System.Windows.Window>().Select(w=>new System.Windows.Interop.WindowInteropHelper(w).Handle).Where(h=>h!=0).ToArray();
        guide.Show();numbers.Show();Show();Pump(60);
        int bands=ListeningGlow.Panels().Length*4;
        void Verify(string when){
            Check(Layered(caption.Handle)&&OwnAlpha(caption.Handle)&&Layered(pointer.Handle)&&OwnAlpha(pointer.Handle),when+": caption and pointer keep their own alpha");
            Check(Layered(guide.Handle)&&OwnAlpha(guide.Handle)&&Layered(numbers.Handle)&&OwnAlpha(numbers.Handle),when+": guide and numbers keep their own alpha");
            var edges=Glow();
            Check(edges.Length==bands&&edges.All(h=>Layered(h)&&OwnAlpha(h)&&(GetWindowLong(h,-20)&0x20)!=0),when+$": {edges.Length} edge lights stay clear and click-through");
        }
        Verify("shown");
        foreach(var (id,name) in changes){Announce(id);Show();Pump(30);Verify("after "+name+" change");}
        guide.Close();numbers.Close();
    }

    // 2. More than one graphics adapter.
    static void Adapters(){
        var names=new List<string>();
        using(var factory=Vortice.DXGI.DXGI.CreateDXGIFactory1<Vortice.DXGI.IDXGIFactory1>())
            for(uint i=0;factory.EnumAdapters1(i,out var adapter).Success;i++)using(adapter)names.Add(adapter.Description1.Description.Trim());
        Log("INFO adapters: "+names.Count);
        foreach(var group in names.GroupBy(n=>n)){
            var room=AdapterBudget.HeadroomMiB(group.Key);
            Check(group.Count()==1?room.HasValue:room==null,"memory budget belongs to one named adapter: "+(room?.ToString()??"none"));
        }
        Check(AdapterBudget.HeadroomMiB("No such adapter")==null,"unknown adapter has no budget");
        // The orb is copied through ordinary memory, so the display may belong to either adapter.
        byte[] Frame(bool software){
            var target=new System.Windows.Media.Imaging.WriteableBitmap(280,180,96,96,System.Windows.Media.PixelFormats.Pbgra32,null);
            using var gpu=new Gpu(280,180,software);
            gpu.Render(target,stackalloc float[]{.3f,.5f,1,0,0,0,0,1,280,180,1,1,0,0,0,0});
            var data=new byte[280*180*4];target.CopyPixels(data,1120,0);return data;
        }
        foreach(bool software in new[]{false,true}){
            var data=Frame(software);int lit=0;for(int i=3;i<data.Length;i+=4)if(data[i]>8)lit++;
            Check(lit>500&&data[3]==0,(software?"software":"hardware")+$" orb frame reaches ordinary memory, {lit} lit pixels, clear corner");
        }
    }

    // 3 and 7. Elevated targets, and takeover without a visible pointer.
    static void Targets(){
        using var self=Process.GetCurrentProcess();
        Check(Desktop.FaultStandardUser((uint)self.Id),"this process counts as an ordinary app");
        int tried=0,refused=0;
        foreach(var p in Process.GetProcesses())using(p)
            if(p.ProcessName is "services" or "lsass" or "csrss" or "wininit" or "winlogon"){tried++;if(!Desktop.FaultStandardUser((uint)p.Id))refused++;}
        Check(tried>0&&refused==tried,$"processes above this one are refused: {refused} of {tried}");
        // A 3D game holds the pointer still. New input still changes the time.
        var spot=new Point(960,540);var start=new Desktop.Activity(1000,spot,5);
        Check(!start.SameInput(new(1016,spot,5)),"input with a pointer that does not move is a takeover");
        Check(!Desktop.SeparateMotion(start,new(1016,spot,5),new Rectangle(0,0,100,100),false,true),"a held pointer is never treated as harmless movement");
        Check(start.SameInput(new(1000,spot,5)),"no input is not a takeover");
        // A hand resting on the mouse during the arrow's trip.
        Desktop.Activity After(uint at,int dx)=>new(at,new(960+dx,540),5);
        Desktop.TripWatch.Begin(start);
        Check(Desktop.TripWatch.Next(After(1016,1),false,true)&&Desktop.TripWatch.Next(After(1030,-2),false,true)&&start.SameInput(After(1030,-2)),"tiny verified movements during a trip are a resting hand");
        Check(!start.SameInput(After(1050,0)),"input after the last reading is a takeover");
        Check(!new Desktop.Activity(1001,spot,5).SameInput(After(1030,0)),"the allowance belongs to one starting moment");
        foreach(var (why,dx,held,move) in new[]{("a larger movement",4,false,true),("a held button or key",0,true,true),("a key or wheel",0,false,false)}){
            Desktop.TripWatch.Begin(start);Desktop.TripWatch.Next(After(1016,1),false,true);
            bool kept=Desktop.TripWatch.Next(After(1030,dx),held,move);
            Desktop.TripWatch.Next(After(1040,0),false,true);
            Check(!kept&&!start.SameInput(After(1040,0)),why+" during a trip is a takeover, also when tiny movements follow");
        }
        string stopped="";
        try{InspectionGuard.RequirePointer(spot,null);}catch(InputTakeoverException e){stopped=e.Message;}
        Check(stopped!="","an unreadable pointer stops the task: "+stopped);
    }

    // A borderless window over the whole display that draws its own buttons.
    static void Game(){
        using var form=new Forms.Form{Text="Fixture game",FormBorderStyle=Forms.FormBorderStyle.None,TopMost=true,
            StartPosition=Forms.FormStartPosition.Manual,Bounds=Forms.Screen.PrimaryScreen!.Bounds};
        form.Paint+=(_,e)=>e.Graphics.FillRectangle(Brushes.DarkGreen,100,100,300,80);
        form.MouseDown+=(_,_)=>File.WriteAllText("game-clicked","");
        form.Shown+=(_,_)=>{Console.WriteLine(form.Handle);Console.Out.Flush();};
        new Thread(()=>{Console.In.ReadToEnd();form.BeginInvoke(form.Close);}){IsBackground=true}.Start();
        Forms.Application.Run(form);
    }
    static void FullScreen(){
        using var game=Process.Start(new ProcessStartInfo(Environment.ProcessPath!,"--game"){UseShellExecute=false,RedirectStandardInput=true,RedirectStandardOutput=true})!;
        try{
            nint h=nint.Parse(game.StandardOutput.ReadLine()!);
            string Try(Action work){try{work();return "";}catch(Exception e) when(e is InvalidOperationException or InputTakeoverException){return e.Message;}}
            string reason="",found="";
            string inspected=Try(()=>{Desktop.Inspect(h);found=Desktop.DirectClick(h,"click Start",out reason);});
            Check(found=="","full-screen window without controls: nothing is chosen locally. "+reason+inspected);
            string clicked=Try(()=>Desktop.Execute(h,"click","",500,500));
            Check(clicked!=""&&!File.Exists("game-clicked"),"full-screen window: a click by position is refused, "+clicked);
            string pictured=Try(()=>Operator.Capture(h));
            Log("INFO full-screen window picture: "+(pictured==""?"available":pictured));
        }finally{game.StandardInput.Close();if(!game.WaitForExit(3000))game.Kill();}
    }

    // 4. Handles and memory after many cycles.
    static readonly List<string> cycled=new();
    readonly record struct Use(uint Gdi,uint User,double Private,double Working);
    static Use Now(){
        for(int i=0;i<2;i++){GC.Collect();GC.WaitForPendingFinalizers();Pump();}
        using var p=Process.GetCurrentProcess();
        // The WPF render thread returns a closed window's bitmaps a little later.
        // Wait for the count to settle. A real leak never comes back down.
        uint low=GetGuiResources(p.Handle,0);
        for(int still=0;still<10;){
            Pump(50);uint now=GetGuiResources(p.Handle,0);
            if(now<low){low=now;still=0;}else still++;
        }
        p.Refresh();
        return new(GetGuiResources(p.Handle,0),GetGuiResources(p.Handle,1),p.PrivateMemorySize64/1048576d,p.WorkingSet64/1048576d);
    }
    static void Cycle(string name,int count,Action<int> work){
        string only=Environment.GetEnvironmentVariable("GODVIEW_FAULT_ONLY")??"";
        if(only!=""&&only!=name)return;
        cycled.Add(name);
        count*=int.Parse(Environment.GetEnvironmentVariable("GODVIEW_FAULT_SCALE")??"1");
        var watch=Stopwatch.StartNew();
        for(int i=0;i<count/4;i++)work(i);
        var first=Now();uint gdi=0,user=0;using var p=Process.GetCurrentProcess();
        var steps=new List<Use>();
        for(int i=0;i<count;i++){
            work(i);
            if(i%(count/4)==count/4-1)steps.Add(Now());
            if(i%10==0){gdi=Math.Max(gdi,GetGuiResources(p.Handle,0));user=Math.Max(user,GetGuiResources(p.Handle,1));}
        }
        var last=steps[^1];
        Log($"INFO {name}: {count} cycles, {watch.Elapsed.TotalSeconds:0.0} s, GDI {first.Gdi}>{string.Join(">",steps.Select(s=>s.Gdi))} (peak {gdi}), USER {first.User}>{last.User} (peak {user}), private {first.Private:0.0}>{string.Join(">",steps.Select(s=>s.Private.ToString("0.0")))} MiB, managed {GC.GetTotalMemory(false)/1048576d:0.0} MiB, working {first.Working:0.0}>{last.Working:0.0} MiB");
        Check((int)last.Gdi-first.Gdi<=4&&(int)last.User-first.User<=4,name+": handles are returned");
        Check(last.Private-first.Private<12,name+": private memory is steady");
    }
    static void Soak(){
        Check(FindWindow("Shell_TrayWnd",null)==0,"no taskbar on this desktop, so no icon can appear");
        // The app always has a window of its own. Without one, an empty private
        // desktop holds each new topmost window for two seconds.
        var main=new System.Windows.Window{WindowStyle=System.Windows.WindowStyle.None,AllowsTransparency=true,Topmost=true,ShowInTaskbar=false,Width=300,Height=200};
        main.Show();Pump(200);
        using(var caption=new FollowCaption())
            Cycle("caption",3000,i=>{caption.Present("Words number "+i,i%4,0);caption.Present("More words number "+i,1,0);if(i%3==0)caption.Hide();if(i%20==0)Pump();});
        using(var pointer=new OrbitPointer())
            Cycle("pointer",5000,i=>{pointer.Track(new Point(200+i%300,200),false);if(i%3==0)pointer.Hide();if(i%50==0)Pump();});
        Cycle("guide arrow",1500,i=>{var g=GuideOverlay.Create(new Rectangle(300+i%200,300,40,20),"Save "+i)!;g.Show();g.Update();g.Close();if(i%20==0)Pump();});
        var board=Board();
        Cycle("number labels",800,i=>{var n=new NumberBoard(board,0);n.Show();n.Update();n.Dispose();if(i%20==0)Pump();});
        Cycle("display label",600,i=>{var f=Desktop.FaultPlate("Note "+i,"");f.Close();if(i%20==0)Pump();});
        Cycle("display shape",600,i=>{var f=Desktop.FaultPlate("","circle");f.Close();if(i%20==0)Pump();});
        using(var glow=new ListeningGlow())
        {
            double shown=0;int times=0;
            Cycle("edge lights",40,i=>{
                var watch=Stopwatch.StartNew();glow.Sync(true,false,i%2==0);shown+=watch.Elapsed.TotalMilliseconds;times++;
                Pump();glow.Sync(true,false,i%2!=0);glow.Sync(false,false);Pump();
            });
            if(times>0)Log($"INFO edge lights: {ListeningGlow.Panels().Length*4} windows built in {shown/times:0} ms on average");
        }
        var orb=new OrbitField{Width=140,Height=90,Mode=1};
        var host=new System.Windows.Window{WindowStyle=System.Windows.WindowStyle.None,AllowsTransparency=true,ShowActivated=false,ShowInTaskbar=false,Width=300,Height=200,Content=orb};
        Cycle("orb",120,i=>{orb.Width=140+i%5*20;host.Show();Pump(12);host.Hide();Pump();});
        if(cycled.Contains("orb"))Check(orb.Frames>100,$"orb was really drawn: {orb.Frames} frames, {orb.Driver}");
        host.Close();
        if(FindWindow("Shell_TrayWnd",null)==0)
            Cycle("tray icon",200,_=>{
                using var icon=Icon.ExtractAssociatedIcon(Environment.ProcessPath!)!;
                using var menu=new Forms.ContextMenuStrip();menu.Items.Add("Show");menu.Items.Add("Quit");
                using var tray=new Forms.NotifyIcon{Icon=icon,Text="fixture",Visible=true,ContextMenuStrip=menu};
            });
    }
}
