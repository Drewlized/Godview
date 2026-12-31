using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using Forms=System.Windows.Forms;

namespace DrewOrbit;

// How fast live mode reacts on this PC, and how much of the processor and the graphics card it takes. It opens one small window of its own that
// never takes the front. Live mode's own loop watches it. The mouse is a made-up one, so the real mouse, the keyboard and the sound aren't used.
// No model is loaded, no picture is saved and nothing in Windows changes. Esc ends it, and it ends on its own within 75 seconds.
static class SpeedTrial
{
    const int Longest=75_000;
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
    [DllImport("shell32.dll")] static extern int SHQueryUserNotificationState(out int state);
    static readonly object gate=new();static StreamWriter? file;
    static void Log(string text){lock(gate){Console.WriteLine(text);file?.WriteLine(text);file?.Flush();}}
    static double Clock()=>(DateTime.UtcNow-DateTime.UnixEpoch).TotalMilliseconds;
    static readonly System.Globalization.CultureInfo Plain=System.Globalization.CultureInfo.InvariantCulture;

    [STAThread] static int Main(string[] args){
        System.Globalization.CultureInfo.CurrentCulture=Plain;
        Forms.Application.SetHighDpiMode(Forms.HighDpiMode.PerMonitorV2);
        if(args.Length>0 && args[0]=="--window"){ShowWindow();return 0;}
        file=new StreamWriter("result.txt",false);
        // 5 to 7: ordinary use, also with quiet hours. Everything else is a full-screen program, a presentation or a locked PC.
        if(SHQueryUserNotificationState(out int state)!=0 || state is not (5 or 6 or 7)){Log($"NOT STARTED A full-screen program is open or the PC is locked ({state})");return 3;}
        using var window=Process.Start(new ProcessStartInfo(Environment.ProcessPath!,"--window"){UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true})!;
        void End(string why,int code){Log(why);try{window.Kill();}catch(Exception){}Environment.Exit(code);}
        // Only asks whether Esc is down. The key still goes to the program the person is using.
        new Thread(()=>{
            for(long end=Environment.TickCount64+Longest;;Thread.Sleep(15)){
                if(GetAsyncKeyState(27)<0)End("STOPPED Esc",2);
                if(Environment.TickCount64>end)End("STOPPED It took too long",2);
            }
        }){IsBackground=true}.Start();
        int bad=0;
        try{bad=Measure(window);}catch(Exception e){bad++;Log("FAIL "+e.ToString().ReplaceLineEndings(" "));}
        End((bad==0?"PASS":"FAIL")+" speed trial",bad==0?0:1);
        return 1;
    }
    sealed class Silent:ILiveEars{public int Hear(float[] into,out long at){at=0;return 0;}}
    sealed class PretendHand(Action moved):IGlideHand{public double Least=>1;public bool Presses=>false;public bool Move(double by){moved();return true;}public void Dispose(){}}
    static int Measure(Process window){
        nint h=0;var news=new List<(string What,double At)>();
        new Thread(()=>{while(window.StandardOutput.ReadLine() is {} l){if(l.StartsWith("window "))h=nint.Parse(l[7..]);else{var p=l.Split(' ');lock(news)news.Add((p[0],double.Parse(p[1],Plain)));}}}){IsBackground=true}.Start();
        void Say(string text){lock(window){window.StandardInput.WriteLine(text);window.StandardInput.Flush();}}
        for(int i=0;i<800 && Volatile.Read(ref h)==0;i++)Thread.Sleep(10);
        if(h==0)throw new Exception("The test window didn’t open.");
        Log($"SETUP {Environment.OSVersion.VersionString} · processors {Environment.ProcessorCount}");
        Thread.Sleep(1500);
        using var load=new Load();if(load.NoGraphics!=null)Log("NOT TESTED graphics card · its counters can’t be read: "+load.NoGraphics);
        using var eyes=new OwnWindowEyes(h);int bad=0;
        // The same PC without live mode, with the same window drawing the same things, before and after.
        (double Own,double Whole,double? Card) Part(string what,int ms,Action? work=null){
            Say(what);Thread.Sleep(600);load.Begin();long until=Environment.TickCount64+ms;work?.Invoke();
            int left=(int)(until-Environment.TickCount64);if(left>0)Thread.Sleep(left);return load.End();
        }
        string Busy((double Own,double Whole,double? Card) with,(double Own,double Whole,double? Card) without)=>
            $"live mode takes {with.Own:0}% of one core ({with.Own/Environment.ProcessorCount:0.0}% of the processor) · whole PC {without.Whole:0.0}% without it, {with.Whole:0.0}% with it"+
            (with.Card is {} a && without.Card is {} b?$" · graphics card {b:0.0}% without it, {a:0.0}% with it":" · graphics card not known");
        // ---- A button that becomes ready again and again
        {
            var calm=Part("buttons",6000);
            eyes.Looks.Clear();lock(eyes.Lists)eyes.Lists.Clear();var presses=new List<double>();int wrong=0;long looks=0;lock(news)news.Clear();
            var mouse=new PretendMouse(h,p=>{lock(presses)presses.Add(Clock());},_=>Say("press"));
            var plan=LivePlan.Read("""{"do":"repeat","start":"","press":"Next","me":"Max","order":"stop","then":"Leave"}""","Keep pressing Next until a voice tells Max to stop, then press Leave.")!;
            string ended="";
            var busy=Part("buttons",15000,()=>{
                using var stop=new CancellationTokenSource(15000);var loop=new LiveLoop(plan,eyes,new Silent(),null,mouse,_=>false);
                ended=loop.Run(stop.Token).GetAwaiter().GetResult().Text;looks=loop.Looks;
            });
            Thread.Sleep(200);var react=new List<double>();double[] ready;lock(news)ready=news.Where(n=>n.What=="ready").Select(n=>n.At).ToArray();
            foreach(double at in ready){double next=ready.FirstOrDefault(r=>r>at,double.MaxValue);var hit=presses.Where(p=>p>=at && p<next).ToArray();if(hit.Length>0)react.Add(hit[0]-at);}
            lock(news)wrong=news.Count(n=>n.What=="wrong");
            bool good=react.Count>=5 && wrong==0;if(!good)bad++;
            Log($"{(good?"PASS":"FAIL")} From “the button is ready” to the press · {Spread(react)} · {react.Count} of {ready.Length} times, {wrong} presses while it was off · {looks/15.0:0} looks a second{(ended=="Stopped."?"":" · ended: "+ended)}");
            Log($"NOTE a picture: {Spread(eyes.Looks)} · the list of buttons: {Spread(eyes.Lists)} · asking what is under the mouse: {Spread(eyes.Asks)}");
            Log("LOAD while it waits for a button · "+Busy(busy,calm));
        }
        // ---- Things that move, watched picture by picture
        {
            var calm=Part("cups",6000);eyes.Looks.Clear();long looks=0;string ended="";
            var plan=LivePlan.Read("""{"do":"follow","start":"","thing":"coin","among":"cups","cue":"guess"}""","Follow the coin under the cups and pick the right cup when it says guess.")!;
            var busy=Part("cups",10000,()=>{
                using var stop=new CancellationTokenSource(10000);var loop=new LiveLoop(plan,eyes,new Silent(),null,new PretendMouse(h,_=>{},_=>{}),_=>false);
                ended=loop.Run(stop.Token).GetAwaiter().GetResult().Text;looks=loop.Looks;
            });
            bool good=looks>150;if(!good)bad++;
            Log($"{(good?"PASS":"FAIL")} It follows moving things · {looks/10.0:0} looks a second · a picture: {Spread(eyes.Looks)}{(ended=="Stopped."?"":" · ended: "+ended)}");
            Log("LOAD while it follows moving things · "+Busy(busy,calm));
        }
        // ---- "Wait" while something scrolls. The words come as text, because no model listens here.
        {
            var calm=Part("still",4000);var moves=new List<double>();var wait=new List<double>();var on=new List<double>();
            var busy=Part("still",12000,()=>{
                using var stop=new CancellationTokenSource(12000);
                var loop=new LiveLoop(LivePlan.For(GlideRequest.Read("scroll slowly while I read")!),eyes,new Silent(),null,new PretendMouse(h,_=>{},_=>{}),_=>false){Hand=new PretendHand(()=>{lock(moves)moves.Add(Clock());})};
                var run=loop.Run(stop.Token);int id=0;Thread.Sleep(600);
                for(int i=0;i<12 && !run.IsCompleted;i++){
                    double at=Clock();loop.Tell(new("wait",true,id++,0));Thread.Sleep(420);lock(moves)wait.Add(moves.Where(m=>m>=at).DefaultIfEmpty(at).Max()-at);
                    at=Clock();loop.Tell(new("keep going",true,id++,0));Thread.Sleep(420+i*7);lock(moves)on.Add(moves.Where(m=>m>=at).DefaultIfEmpty(at+9999).Min()-at);
                }
                stop.Cancel();run.GetAwaiter().GetResult();
            });
            bool good=wait.Count>=10 && wait.Max()<200 && on.Max()<400;if(!good)bad++;
            Log($"{(good?"PASS":"FAIL")} From the word “wait” to standing still · {Spread(wait)} · from “keep going” to moving · {Spread(on)}");
            Log("LOAD while something moves slowly · "+Busy(busy,calm));
        }
        Say("bye");using var me=Process.GetCurrentProcess();Log($"NOTE this test used {me.PeakWorkingSet64/1048576} MB of memory");
        return bad;
    }
    static string Spread(List<double> all){
        lock(all){
            if(all.Count==0)return "none";
            var s=all.Order().ToArray();return $"middle {s[s.Length/2]:0.0} ms, 95% within {s[(int)(s.Length*.95)]:0.0} ms, longest {s[^1]:0.0} ms";
        }
    }

    // ---- The small window: on top, never active, in the lower right corner
    sealed class QuietForm:Forms.Form{
        internal QuietForm(){DoubleBuffered=true;}
        protected override bool ShowWithoutActivation=>true;
        protected override Forms.CreateParams CreateParams{get{var p=base.CreateParams;p.ExStyle|=0x08000008;return p;}}
        // A click on it doesn't bring it to the front either.
        protected override void WndProc(ref Forms.Message m){if(m.Msg==0x21){m.Result=3;return;}base.WndProc(ref m);}
    }
    static void ShowWindow(){
        var place=Forms.Screen.PrimaryScreen!.WorkingArea;var size=new Size(Math.Min(640,place.Width/2),Math.Min(420,place.Height/2));
        using var form=new QuietForm{Text="GODVIEW speed test · Esc stops it",StartPosition=Forms.FormStartPosition.Manual,BackColor=Color.WhiteSmoke,ForeColor=Color.Black,Bounds=new(new Point(place.Right-size.Width-20,place.Bottom-size.Height-20),size)};
        int w=form.ClientSize.Width,h=form.ClientSize.Height;
        var next=new Forms.Button{Text="Next",Bounds=new(w/8,h/4,w/4,h/6),Enabled=false};var leave=new Forms.Button{Text="Leave",Bounds=new(w*5/8,h/4,w/4,h/6)};
        form.Controls.AddRange([next,leave]);
        string job="still";var random=new Random(5);var clock=Stopwatch.StartNew();
        void Out(string what){Console.WriteLine(what+" "+Clock().ToString("0.0",Plain));Console.Out.Flush();}
        var ready=new Forms.Timer();ready.Tick+=(_,_)=>{ready.Stop();if(job!="buttons")return;next.Enabled=true;next.Update();Out("ready");};
        void Again(){next.Enabled=false;ready.Interval=250+random.Next(500);ready.Start();}
        // Three gray cups that change places, one pair every second.
        int[] at=[0,1,2];int a=0,b=1;double turn=0;
        var draw=new Forms.Timer{Interval=16};
        draw.Tick+=(_,_)=>{
            if(job!="cups")return;
            double t=clock.ElapsedMilliseconds/1000.0;
            if(Math.Floor(t)!=turn){(at[a],at[b])=(at[b],at[a]);turn=Math.Floor(t);a=random.Next(3);b=(a+1+random.Next(2))%3;}
            form.Invalidate();
        };
        form.Paint+=(_,e)=>{
            if(job!="cups")return;
            double part=Math.Clamp((clock.ElapsedMilliseconds/1000.0-turn-.3)/.6,0,1);part=part*part*(3-2*part);
            for(int i=0;i<3;i++){
                double X(int place)=>w*(.12+.3*place);double x=X(at[i]),y=h*.6;
                if(i==a || i==b){double to=X(at[i==a?b:a]);x+=(to-x)*part;y+=(i==a?-1:1)*Math.Sin(part*Math.PI)*h*.12;}
                e.Graphics.FillRectangle(Brushes.DimGray,(float)x,(float)y,w*.14f,h*.2f);
            }
        };
        form.Shown+=(_,_)=>{Console.WriteLine("window "+form.Handle);Console.Out.Flush();draw.Start();};
        // Closes with the program that opened it, whatever happens to that one.
        new Thread(()=>{
            while(Console.In.ReadLine() is {} line)
                form.BeginInvoke(()=>{
                    if(line=="bye"){form.Close();return;}
                    if(line=="press"){if(job=="buttons"){if(next.Enabled)Again();else Out("wrong");}return;}
                    job=line;next.Visible=leave.Visible=job!="cups";ready.Stop();next.Enabled=false;
                    if(job=="buttons")Again();form.Invalidate();
                });
            Environment.Exit(0);
        }){IsBackground=true}.Start();
        Forms.Application.Run(form);
    }
}
