using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using NAudio.Wave;
using Forms=System.Windows.Forms;

namespace DrewOrbit;

// Copied into a test build by LiveTrial.ps1. Tries live mode's eyes, ears and stops on real Windows, with windows and tones of its own.
// No model, no page, no microphone. The windows and the tones are programs of their own, like any other app.
static partial class LiveTrial
{
    static int passed,failed,skipped;
    static void Log(string text)=>File.AppendAllText("verification.txt",text+Environment.NewLine);
    static void Check(bool ok,string name,string seen=""){if(ok)passed++;else failed++;Log((ok?"PASS ":"FAIL ")+name+(seen==""?"":" · "+seen));}
    static void Skip(string name,string why){skipped++;Log("NOT TESTED "+name+" · "+why);}

    [DllImport("user32.dll")] static extern bool SetCursorPos(int x,int y);
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(nint h);
    [DllImport("user32.dll")] static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] static extern void mouse_event(uint flags,int x,int y,int data,nuint extra);
    [DllImport("user32.dll")] static extern void keybd_event(byte key,byte scan,uint flags,nuint extra);
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll")] static extern bool SystemParametersInfo(uint action,uint value,nint data,uint how);
    [DllImport("user32.dll")] static extern bool RegisterHotKey(nint h,int id,uint with,uint key);
    [DllImport("user32.dll")] static extern int GetMessage(out Message m,nint h,uint from,uint to);
    [DllImport("user32.dll")] static extern bool PostThreadMessage(uint thread,uint message,nint w,nint l);
    [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
    [DllImport("winmm.dll")] static extern uint waveOutGetNumDevs();
    [StructLayout(LayoutKind.Sequential)] struct Message{public nint Window;public uint Kind;public nint W,L;public uint Time;public int X,Y;public uint More;}
    static bool Up()=>GetAsyncKeyState(1)>=0 && GetAsyncKeyState(2)>=0;

    // ---- The other programs
    sealed class TestForm:Forms.Form{
        internal bool Quiet;
        protected override bool ShowWithoutActivation=>Quiet;
        protected override Forms.CreateParams CreateParams{get{var p=base.CreateParams;if(Quiet)p.ExStyle|=0x08000008;return p;}} // Never active, on top.
    }
    static readonly object outGate=new();
    static void Out(string text){lock(outGate){Console.Out.WriteLine(text);Console.Out.Flush();}}
    static void ShowWindow(string title,Rectangle at,string color,bool main,bool quiet){
        Forms.Application.EnableVisualStyles();
        using var form=new TestForm{Text=title,StartPosition=Forms.FormStartPosition.Manual,Bounds=at,BackColor=Color.FromName(color),Quiet=quiet};
        var parts=new List<(string Name,Forms.Control Of)>();
        if(main){
            foreach(var (c,x) in new[]{(Color.Red,20),(Color.Lime,160),(Color.Blue,300)})parts.Add((c.Name,new Forms.Panel{BackColor=c,Bounds=new(x,20,120,90)}));
            foreach(var (n,x,on) in new[]{("Alpha",20,true),("Leave",160,true),("Beta",300,false)}){
                var b=new Forms.Button{Text=n,Bounds=new(x,140,120,44),Enabled=on};b.Click+=(_,_)=>Out("click "+n);parts.Add((n,b));
            }
            parts.Add(("Some words",new Forms.Label{Text="Some words",Bounds=new(20,210,140,24)}));
            form.Controls.AddRange(parts.Select(p=>p.Of).ToArray());
        }
        void Places(){foreach(var (n,c) in parts){var r=c.RectangleToScreen(c.ClientRectangle);if(c is Forms.Button)r=form.RectangleToScreen(c.Bounds);Out($"place {n}|{r.X}|{r.Y}|{r.Width}|{r.Height}");}}
        form.Shown+=(_,_)=>{Places();Out("window "+form.Handle);};
        new Thread(()=>{
            while(Console.In.ReadLine() is {} line)
                form.BeginInvoke(()=>{
                    var w=line.Split(' ');
                    if(w[0]=="front"){form.Activate();SetForegroundWindow(form.Handle);}
                    if(w[0]=="size"){form.Bounds=new(int.Parse(w[1]),int.Parse(w[2]),int.Parse(w[3]),int.Parse(w[4]));Places();}
                    Out("done "+line);
                });
            form.BeginInvoke(form.Close);
        }){IsBackground=true}.Start();
        Forms.Application.Run(form);
    }
    sealed class Sine(double hz):ISampleProvider{
        long n;public WaveFormat WaveFormat {get;}=WaveFormat.CreateIeeeFloatWaveFormat(48000,2);
        public int Read(float[] b,int offset,int count){for(int i=0;i<count;i+=2,n++)b[offset+i]=b[offset+i+1]=(float)(.2*Math.Sin(2*Math.PI*hz*n/48000));return count;}
    }
    static void Tone(double hz){
        if(hz>0){var o=new WaveOutEvent();o.Init(new Sine(hz));o.Play();}
        Out("window 1");while(Console.In.ReadLine()!=null){}
        Environment.Exit(0);
    }
    sealed class Other:IDisposable{
        internal readonly Process P;internal volatile nint Window;internal readonly ConcurrentQueue<string> Lines=new(),Spots=new();
        internal Other(params string[] args){
            P=Process.Start(new ProcessStartInfo(Environment.ProcessPath!,args){UseShellExecute=false,RedirectStandardInput=true,RedirectStandardOutput=true})!;
            new Thread(()=>{while(P.StandardOutput.ReadLine() is {} l){if(l.StartsWith("place "))Spots.Enqueue(l);else Lines.Enqueue(l);if(l.StartsWith("window "))Window=nint.Parse(l[7..]);}}){IsBackground=true}.Start();
            if(!Until(()=>Window!=0 || P.HasExited,15000) || Window==0)throw new Exception("The test program "+args[0]+" didn’t start.");
        }
        internal void Say(string text){while(Lines.TryDequeue(out _)){}P.StandardInput.WriteLine(text);P.StandardInput.Flush();Until(()=>Lines.Contains("done "+text),3000);}
        internal Dictionary<string,Rectangle> Places()=>Spots.Select(l=>l[6..].Split('|')).GroupBy(p=>p[0]).ToDictionary(g=>g.Key,g=>{var p=g.Last();return new Rectangle(int.Parse(p[1]),int.Parse(p[2]),int.Parse(p[3]),int.Parse(p[4]));});
        internal int Clicks(string name)=>Lines.Count(l=>l=="click "+name);
        public void Dispose(){try{P.StandardInput.Close();if(!P.WaitForExit(3000))P.Kill();}catch(InvalidOperationException){}P.Dispose();}
    }
    static bool Until(Func<bool> done,int ms){for(long end=Environment.TickCount64+ms;Environment.TickCount64<end;Thread.Sleep(5))if(done())return true;return done();}
    static bool Front(Other w){
        for(int i=0;i<8 && GetForegroundWindow()!=w.Window;i++){SetForegroundWindow(w.Window);w.Say("front");Thread.Sleep(100);}
        Thread.Sleep(150);return GetForegroundWindow()==w.Window;
    }

    [STAThread] static int Main(string[] args){
        if(args.Length>0){
            if(args[0]=="--window")ShowWindow(args[1],new(int.Parse(args[2]),int.Parse(args[3]),int.Parse(args[4]),int.Parse(args[5])),args[6],args[7]=="main",args[7]=="quiet");
            if(args[0]=="capture"){
                AppPaths.UseIsolatedLocalDataRoot(Path.GetFullPath("ONLY-FIXTURE"));
                try{return CaptureTrial();}catch(Exception e){Log("FAIL capture trial · "+e.ToString().ReplaceLineEndings(" "));return 1;}
            }
            if(args[0]=="--moving")Moving(args[1],new(int.Parse(args[2]),int.Parse(args[3]),int.Parse(args[4]),int.Parse(args[5])));
            if(args[0]=="--glide")GlideWindow();
            if(args[0]=="--slide")SlideWindow();
            if(args[0]=="slide"){
                AppPaths.UseIsolatedLocalDataRoot(Path.GetFullPath("ONLY-FIXTURE"));
                Task.Run(SlideAll).GetAwaiter().GetResult();
                Log($"{passed} passed, {failed} failed, {skipped} not tested");Log((failed==0?"PASS":"FAIL")+" slide trial");return failed;
            }
            if(args[0]=="react"){
                AppPaths.UseIsolatedLocalDataRoot(Path.GetFullPath("ONLY-FIXTURE"));
                Task.Run(ReactAll).GetAwaiter().GetResult();
                Log($"{passed} passed, {failed} failed, {skipped} not tested");Log((failed==0?"PASS":"FAIL")+" react trial");return failed;
            }
            if(args[0]=="glide"){
                AppPaths.UseIsolatedLocalDataRoot(Path.GetFullPath("ONLY-FIXTURE"));
                Task.Run(GlideAll).GetAwaiter().GetResult();
                Log($"{passed} passed, {failed} failed, {skipped} not tested");Log((failed==0?"PASS":"FAIL")+" glide trial");return failed;
            }
            if(args[0]=="--tone")Tone(double.Parse(args[1],System.Globalization.CultureInfo.InvariantCulture));
            return 0;
        }
        AppPaths.UseIsolatedLocalDataRoot(Path.GetFullPath("ONLY-FIXTURE"));
        // As in the app, everything runs beside the window's thread.
        Task.Run(All).GetAwaiter().GetResult();
        Log($"{passed} passed, {failed} failed, {skipped} not tested");
        Log((failed==0?"PASS":"FAIL")+" live trial");
        return failed;
    }
    static async Task All(){
        SystemParametersInfo(0x2001,0,0,0); // Lets this test bring windows forward.
        Log($"SETUP {Environment.OSVersion.VersionString} · displays {string.Join(" ",Forms.Screen.AllScreens.Select(s=>s.Bounds))} · processors {Environment.ProcessorCount} · sound outputs {waveOutGetNumDevs()}");
        async Task Part(string name,Func<Task> work){try{await work();}catch(Exception e){Check(false,name,e.ToString().ReplaceLineEndings(" "));}if(!Up()){Check(false,name+" left a button down");mouse_event(4|0x10,0,0,0,0);}}
        await Part("Picture",()=>{Picture();return Task.CompletedTask;});
        await Part("Stops",Stops);
        await Part("Sound",()=>{Sound();return Task.CompletedTask;});
    }
    static uint At(LiveFrame f,int x,int y){int o=((y-f.Origin.Y)*f.Width+x-f.Origin.X)*4;return BitConverter.ToUInt32(f.Pixels,o)&0xffffff;}
    static double Share(LiveFrame f,Rectangle r,uint color){
        int hit=0,all=0;for(int y=r.Top;y<r.Bottom;y++)for(int x=r.Left;x<r.Right;x++){all++;if(At(f,x,y)==color)hit++;}
        return all==0?0:(double)hit/all;
    }
    static Rectangle Middle(Rectangle r)=>Rectangle.Inflate(r,-3,-3);

    static void Picture(){
        using var behind=new Other("--window","Behind","40","30","760","560","Cyan","plain");
        using var main=new Other("--window","Live trial","90","70","560","360","White","main");
        var frame=new LiveFrame();
        Check(Front(main),"The test window is in front");
        using var eyes=new Desktop.LiveWindowEyes(main.Window);
        Check(eyes.Look(frame),"It can take a picture");
        var places=main.Places();
        void Colors(string when){
            foreach(var (n,c) in new[]{("Red",0xff0000u),("Lime",0x00ff00u),("Blue",0x0000ffu)}){double s=Share(frame,Middle(places[n]),c);Check(s==1,$"{when}: the {n} area has the right color in the right place",$"{s:P1}");}
        }
        Colors("Picture");
        int strange=0;for(int i=0;i<frame.Width*frame.Height;i++)if((BitConverter.ToUInt32(frame.Pixels,i*4)&0xffffff)==0x00ffff)strange++;
        // The window's round corners can show a few points of what is behind it.
        Check(strange<200,"The window behind it is not in the picture, apart from the round corners",$"{strange} points");

        var time=Stopwatch.StartNew();var list=eyes.Controls()??[];long read=time.ElapsedMilliseconds;
        foreach(string n in new[]{"Alpha","Leave","Beta","Some words"}){
            var c=list.Where(i=>i.Name==n).ToList();
            if(c.Count!=1){Check(false,$"The window lists “{n}” once",$"{c.Count} times of {list.Count}");continue;}
            var there=c[0].Place;there.Offset(frame.Origin);var want=places[n];
            bool near=Math.Abs(there.X-want.X)<=2 && Math.Abs(there.Y-want.Y)<=2 && Math.Abs(there.Width-want.Width)<=4 && Math.Abs(there.Height-want.Height)<=4;
            Check(near && c[0].Enabled==(n!="Beta") && c[0].Kind==(n=="Some words"?"Text":"Button"),$"“{n}” is listed with its place, kind and whether it can be pressed",$"{c[0].Kind} {there}, wanted {want}, enabled {c[0].Enabled}, {read} ms");
        }
        Point Center(string n)=>new(places[n].X+places[n].Width/2,places[n].Y+places[n].Height/2);
        Check(eyes.Reaches(Center("Alpha")),"A click on a free place would reach the window");
        foreach(var (n,on) in new[]{("Alpha",true),("Beta",false)}){
            time.Restart();var under=eyes.Under(Center(n));
            Check(under!=null && under.Any(c=>c.Kind=="Button" && c.Name==n && c.Enabled==on),$"It names “{n}” for the spot under the mouse",$"{(under==null?"no answer":string.Join(" in ",under.Select(c=>$"{c.Kind} “{c.Name}”")))}, {time.ElapsedMilliseconds} ms");
        }

        var blue=places["Blue"];
        using(var cover=new Other("--window","Cover",(blue.X+30).ToString(),(blue.Y-60).ToString(),"300","260","Magenta","quiet")){
            Thread.Sleep(300);
            bool look=eyes.Look(frame);int seen=0;for(int i=0;i<frame.Width*frame.Height;i++)if((BitConverter.ToUInt32(frame.Pixels,i*4)&0xffffff)==0xff00ff)seen++;
            var hidden=new Rectangle(blue.X+60,blue.Y+20,40,40);
            Check(look && seen==0 && Share(frame,hidden,0)==1,"A window on top is black in the picture",$"look {look}, {seen} of its points seen, {Share(frame,hidden,0):P0} black");
            Check(Share(frame,Middle(places["Red"]),0xff0000)==1,"The rest of the picture stays");
            Check(!eyes.Reaches(new(hidden.X+20,hidden.Y+20)) && eyes.Reaches(Center("Alpha")),"A covered place can't be clicked, a free one can");
        }
        Check(Front(behind) && !eyes.Look(frame),"No picture while another window is in front");
        Check(Front(main) && eyes.Look(frame),"A picture again when it is back in front");
        foreach(string size in new[]{"60 40 560 360","20 20 800 600","0 0 1024 740"}){
            main.Say("size "+size);Thread.Sleep(250);places=main.Places();
            var each=new List<double>();bool all=true;
            for(int i=0;i<120;i++){long t=Stopwatch.GetTimestamp();all&=eyes.Look(frame);each.Add(Stopwatch.GetElapsedTime(t).TotalMilliseconds);}
            each.Sort();Check(all,$"120 looks at {frame.Width} x {frame.Height}",$"middle {each[60]:0.0} ms, 95% within {each[114]:0.0} ms, longest {each[^1]:0.0} ms");
            Colors($"{frame.Width} x {frame.Height}");
            time.Restart();list=eyes.Controls()??[];Log($"NOTE reading {list.Count} controls took {time.ElapsedMilliseconds} ms");
        }
    }

    sealed class Quiet:ILiveEars{public int Hear(float[] into,out long at){at=0;return 0;}}
    static async Task Stops(){
        using var main=new Other("--window","Live trial","90","70","560","360","White","main");
        using var other=new Other("--window","Another","500","300","420","300","Yellow","plain");
        var plan=LivePlan.Read("""{"do":"repeat","start":"","press":"Alpha","me":"Max","order":"stop","then":"Leave"}""","Keep pressing Alpha until a voice tells Max to stop, then press Leave.")!;
        CancellationTokenSource? stop=null;int keys=0;uint thread=0;bool registered=false;var ready=new ManualResetEvent(false);
        // The same call as the app: Esc without repeats.
        var hot=new Thread(()=>{thread=GetCurrentThreadId();registered=RegisterHotKey(0,2,0x4000,27);ready.Set();while(GetMessage(out var m,0,0,0)>0)if(m.Kind==0x312){Interlocked.Increment(ref keys);stop?.Cancel();}}){IsBackground=true};
        hot.Start();ready.WaitOne();Check(registered,"Esc is registered as the stop key");
        async Task<(LiveEnd End,long Took,int Before,int After,int Leave)> Run(Action act,int delay){
            Front(main);SetCursorPos(760,560);Thread.Sleep(120);while(main.Lines.TryDequeue(out _)){}
            using var eyes=new Desktop.LiveWindowEyes(main.Window);using var source=new CancellationTokenSource(15000);stop=source;
            var loop=new LiveLoop(plan,eyes,new Quiet(),null,Desktop.LiveMouse(),Desktop.LiveRisk,lastInput:Desktop.LastInputAt);current=loop;
            var run=loop.Run(source.Token);
            await Until2(()=>main.Clicks("Alpha")>=2 || run.IsCompleted,6000);await Task.Delay(delay);
            int before=main.Clicks("Alpha");long at=Stopwatch.GetTimestamp();act();
            var end=await run;long took=(long)Stopwatch.GetElapsedTime(at).TotalMilliseconds;stop=null;
            bool up=Up();await Task.Delay(200);
            if(!up)Check(false,"The button is up when it has stopped");
            return (end,took,before,main.Clicks("Alpha"),main.Clicks("Leave"));
        }
        static async Task Until2(Func<bool> done,int ms){for(long end=Environment.TickCount64+ms;Environment.TickCount64<end && !done();)await Task.Delay(5);}
        var random=new Random(3);
        var ways=new (string Name,Action Act,string[] Says)[]{
            ("Esc",()=>{keybd_event(27,1,0,0);Thread.Sleep(30);keybd_event(27,1,2,0);},["Stopped.","key or button","wheel or a key"]),
            ("The mouse",()=>mouse_event(1,60,-45,0,0),["moved the mouse"]),
            ("Another window in front",()=>{SetForegroundWindow(other.Window);if(GetForegroundWindow()!=other.Window)other.Say("front");},["Another window","can’t see","Something covers"]),
            ("A key",()=>{keybd_event(0x87,0,0,0);Thread.Sleep(40);keybd_event(0x87,0,2,0);},["key or button","wheel or a key"]),
            // A turn during one of GODVIEW's own clicks can't be told from the click, so a wheel is turned a few notches, as people do.
            ("The scroll wheel",()=>{for(int i=0;i<5;i++){mouse_event(0x800,0,0,-120,0);Thread.Sleep(35);}},["wheel or a key"]),
        };
        foreach(var way in ways){
            var took=new List<long>();var odd=new List<string>();int more=0,few=0;keys=0;
            for(int i=0;i<12;i++){
                var r=await Run(way.Act,random.Next(5,140));
                took.Add(r.Took);if(r.Before<2)few++;
                // One press can be on its way when the person acts, and the window reports it a moment later.
                if(r.After>r.Before+1)more++;
                if(!way.Says.Any(s=>r.End.Text.Contains(s)))odd.Add(r.End.Text);
            }
            took.Sort();
            Check(few==0,$"{way.Name}: it was pressing before",$"{12-few} of 12");
            Check(more==0 && odd.Count==0 && took[^1]<400,$"{way.Name} ends it at once and nothing is pressed afterwards",$"middle {took[6]} ms, longest {took[^1]} ms, pressed on {more} times{(odd.Count>0?", said: "+string.Join(" / ",odd.Distinct()):"")}");
            if(way.Name=="Esc")Check(keys==12,"The stop key itself arrived every time",$"{keys} of 12");
        }
        {
            var r=await Run(()=>{current!.Tell(new("max please stop",true,0,0));Thread.Sleep(900);stop?.Cancel();},20);
            Check(r.Leave==1 && r.After<=r.Before+4,"The order in the window's sound presses “Leave” once and ends the presses",$"Leave {r.Leave}, Alpha {r.Before} then {r.After}");
        }
        {
            Front(main);using var eyes=new Desktop.LiveWindowEyes(main.Window);
            var end=await new LiveLoop(plan,eyes,new Quiet(),null,Desktop.LiveMouse(),n=>n=="Leave",lastInput:Desktop.LastInputAt).Run(default);
            Check(end.Text.Contains("Leave") && Up(),"A control that needs a question is refused before it starts",end.Text);
        }
        PostThreadMessage(thread,0x12,0,0);
    }
    static LiveLoop? current;

    static double Level(List<float> s,double hz){ // How loud one tone is, where a full tone of the trial gives about 0.2.
        double a=0,b=0;for(int i=0;i<s.Count;i++){double p=2*Math.PI*hz*i/16000;a+=s[i]*Math.Cos(p);b+=s[i]*Math.Sin(p);}
        return s.Count==0?0:2*Math.Sqrt(a*a+b*b)/s.Count;
    }
    static List<float> Listen(ProgramSound from,int ms){
        var all=new List<float>();var block=new float[1600];
        for(long end=Environment.TickCount64+ms;Environment.TickCount64<end;Thread.Sleep(10))for(int n;(n=from.Hear(block,out _))>0;)all.AddRange(block[..n]);
        return all;
    }
    static void Sound(){
        // Opening one program's sound needs no sound device by itself.
        using(var silent=new Other("--tone","0")){
            try{
                using var s=new ProgramSound((uint)silent.P.Id);
                var heard=Listen(s,1500);float loud=heard.Count==0?0:heard.Max(Math.Abs);
                Check(loud<.001 && heard.Count is >16000 and <32000,"A program that plays nothing gives quiet, at the right speed",$"{heard.Count/16} ms of sound in 1500 ms, loudest {loud:0.0000}");
            }catch(COMException e){if(waveOutGetNumDevs()==0)Skip("Opening one program’s sound",e.Message+" There is no sound output here.");else Check(false,"Opening one program’s sound",e.Message);}
            try{using var none=new ProgramSound(0xfffffff0);Log("NOTE a program that doesn’t exist opens too");}catch(COMException e){Log("NOTE a program that doesn’t exist: "+e.Message);}
        }
        if(waveOutGetNumDevs()==0){Skip("Hearing the chosen program and no other","there is no sound output here");return;}
        using var one=new Other("--tone","440");using var two=new Other("--tone","1300");Thread.Sleep(500);
        foreach(var (who,own,others) in new[]{(one,440.0,1300.0),(two,1300.0,440.0)}){
            using var s=new ProgramSound((uint)who.P.Id);Listen(s,300);var heard=Listen(s,1500);
            double mine=Level(heard,own),wrong=Level(heard,others);
            Check(mine>.02 && wrong<mine/100,$"It hears the program that plays {own} Hz and not the other one",$"own {mine:0.0000}, other {wrong:0.000000}, {heard.Count/16} ms of sound");
        }
    }
}
