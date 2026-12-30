using System;
using System.Collections.Generic;
using System.Linq;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Forms=System.Windows.Forms;
using Draw=System.Drawing;
namespace DrewOrbit;

// A consenting person moves the mouse and types while the real request loop
// works on a separate window. Nothing runs until that person presses Start.
// The window counts input times only. It never stores keys or positions.
static class TakeoverTarget
{
    [StructLayout(LayoutKind.Sequential)] struct Last{public uint Size,Time;}
    [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref Last value);
    static readonly object gate=new();
    static void Out(string text){lock(gate){Console.Out.WriteLine(text);Console.Out.Flush();}}
    internal static void Run(bool rehearse){
        Forms.Application.EnableVisualStyles();
        uint fake=1;
        long count=0,first=0,last=0,gap=0,since=Environment.TickCount64;
        uint Read(){
            if(rehearse)return Volatile.Read(ref fake);
            var sample=new Last{Size=(uint)Marshal.SizeOf<Last>()};
            return GetLastInputInfo(ref sample)?sample.Time:0;
        }
        using var form=new Forms.Form{Text="Takeover check - GODVIEW test",ClientSize=new(760,440),
            StartPosition=Forms.FormStartPosition.CenterScreen,MaximizeBox=false,MinimizeBox=false,
            FormBorderStyle=Forms.FormBorderStyle.FixedDialog,BackColor=Draw.Color.White};
        var label=new Forms.Label{Bounds=new(24,96,712,150),Font=new("Segoe UI",22),TextAlign=Draw.ContentAlignment.MiddleCenter,
            Text="Press Start, then do what the big words say.\nIt takes about three minutes."};
        var purpose=new Forms.Label{Bounds=new(24,14,712,78),Font=new("Segoe UI",12),TextAlign=Draw.ContentAlignment.MiddleCenter,ForeColor=Draw.Color.DimGray,
            Text="This is a GODVIEW test. A test copy of GODVIEW tries to press the Settings button below.\nWhen you move the mouse or type, it should stop at once and leave you in control.\nIt only touches this window. Your typing is not saved."};
        var typed=new Forms.TextBox{Bounds=new(24,266,712,40),Font=new("Segoe UI",14),AccessibleName="Practice typing",Visible=false};
        var start=new Forms.Button{Text="Start",Bounds=new(300,260,160,60),Font=new("Segoe UI",16)};
        var stop=new Forms.Button{Text="Stop the check",Bounds=new(24,360,180,50)};
        var goal=new Forms.Button{Text="Settings",Bounds=new(556,360,180,50),TabStop=false};
        form.Controls.AddRange([purpose,label,typed,start,stop,goal]);
        start.Click+=(_,_)=>{form.TopMost=true;start.Visible=false;typed.Visible=true;typed.Focus();Out("start");};
        stop.Click+=(_,_)=>Out("stop button");
        // Report how long the person had been still, measured where the press lands.
        goal.Click+=(_,_)=>{lock(gate)Out("click "+(Environment.TickCount64-(last==0?since:last)));};
        form.FormClosed+=(_,_)=>Out("stop closed");
        form.Shown+=(_,_)=>Out("window "+form.Handle);
        void Show(string text){label.Text=text;typed.Clear();if(typed.Visible)typed.Focus();form.Refresh();}
        new Thread(()=>{
            uint before=Read();
            while(true){
                uint now=Read();long at=Environment.TickCount64;
                if(now!=before)lock(gate){
                    before=now;
                    if(count++==0)first=at;
                    gap=Math.Max(gap,at-(last==0?since:last));last=at;
                }
                Thread.Sleep(5);
            }
        }){IsBackground=true}.Start();
        new Thread(()=>{
            while(Console.In.ReadLine() is {} line){
                var parts=line.Split('|');
                if(parts[0]=="fake")Interlocked.Increment(ref fake);
                if(parts[0]=="reset")lock(gate){count=first=last=gap=0;since=Environment.TickCount64;}
                if(parts[0]=="report")lock(gate)Out($"input {count} {first} {last} {gap}");
                if(parts[0]=="text")form.BeginInvoke(()=>Show(parts[1]));
                if(parts[0]=="press")form.BeginInvoke(start.PerformClick);
                // A slow app keeps inspection waiting while the person takes over. Two
                // seconds outlasts inspection, so the request fails on its own as well.
                if(parts[0]=="freeze")form.BeginInvoke(()=>{Show(parts[2]);Out("frozen");Thread.Sleep(int.Parse(parts[1]));Out("thawed");});
                if(parts[0]=="quit")break;
            }
            form.BeginInvoke(form.Close);
        }){IsBackground=true}.Start();
        Forms.Application.Run(form);
    }
}

public partial class Popup
{
    static nint trialWindow;
    internal static IntPtr TrialForeground()=>trialWindow;
    internal static uint TrialInput=(uint)Environment.TickCount;
    async Task RunTakeoverTrial(bool rehearse){
        void Log(string text)=>File.AppendAllText("verification.txt",text+Environment.NewLine);
        var lines=new ConcurrentQueue<string>();
        int clicks=0;long still=0;bool stopped=false,started=false,frozen=false,thawed=false;nint window=0;string sample="";string? reason=null;
        using var target=Process.Start(new ProcessStartInfo(Environment.ProcessPath!,"--takeover-target"+(rehearse?" --rehearse":"")){
            UseShellExecute=false,RedirectStandardInput=true,RedirectStandardOutput=true})!;
        var reading=Task.Run(()=>{
            while(target.StandardOutput.ReadLine() is {} line){
                if(line.StartsWith("click ")){Volatile.Write(ref still,long.Parse(line[6..]));Interlocked.Increment(ref clicks);}
                else if(line.StartsWith("stop ")){reason??=line[5..];Volatile.Write(ref stopped,true);}
                else if(line=="start")Volatile.Write(ref started,true);
                else if(line=="frozen")Volatile.Write(ref frozen,true);
                else if(line=="thawed")Volatile.Write(ref thawed,true);
                else if(line.StartsWith("window "))Volatile.Write(ref window,nint.Parse(line[7..]));
                else if(line.StartsWith("input "))Volatile.Write(ref sample,line);
            }
            Volatile.Write(ref stopped,true);
        });
        void Send(string text){try{target.StandardInput.WriteLine(text);target.StandardInput.Flush();}catch(IOException){stopped=true;}}
        async Task<bool> Until(Func<bool> done,int limit){
            for(long until=Now+limit;Now<until && !Volatile.Read(ref stopped);await Task.Delay(10))if(done())return true;
            return false;
        }
        async Task<long[]> Input(){
            Volatile.Write(ref sample,"");Send("report");
            await Until(()=>Volatile.Read(ref sample)!="",3000);
            return sample==""?[0,0,0,0]:sample.Split(' ').Skip(1).Select(long.Parse).ToArray();
        }
        void Fake(){TrialInput=(uint)Environment.TickCount;Send("fake");}
        bool Reached(int id,string stage){lock(turnLog)return turnLog.Any(x=>x.EndsWith("ms "+id+" "+stage,StringComparison.Ordinal));}
        int passed=0,failed=0,retried=0,number=930000;
        try{
            Speak.IsChecked=false;ListenEdges.IsChecked=false;Navigate.IsChecked=true;
            await Until(()=>Volatile.Read(ref window)!=0,20000);
            trialWindow=window;
            Log("READY");
            if(rehearse)Send("press");
            if(!await Until(()=>Volatile.Read(ref started),rehearse?5000:3600000)){Log("NOT STARTED");return;}
            var plan=new List<string>();
            foreach(var (kind,times) in rehearse?new[]{("rest",2),("move",2),("type",2),("busy",2),("pause",1)}:new[]{("rest",4),("move",8),("type",8),("busy",4)})
                plan.AddRange(Enumerable.Repeat(kind,times));
            // Begin with movement and spread the untouched trials through the run.
            plan=plan.Select((kind,i)=>(kind,at:plan.Take(i).Count(x=>x==kind)*1.0/plan.Count(x=>x==kind)+(kind=="move"?0:kind=="type"?.01:kind=="busy"?.12:.2)))
                .OrderBy(x=>x.at).Select(x=>x.kind).ToList();
            for(int i=0,attempts=0;i<plan.Count && !stopped;){
                string kind=plan[i];
                if(++attempts>5){Log("INCOMPLETE "+kind);failed++;break;}
                bool busy=kind is "busy" or "pause";
                Send("text|"+$"{i+1} of {plan.Count}\n"+(busy?"Move the mouse in circles and keep going":kind=="rest"?"Hands off for a moment":"Get ready, hands still"));
                if(GetForegroundWindow()!=window){
                    Send("text|Click inside this white window to continue");
                    if(!await Until(()=>GetForegroundWindow()==window,120000))break;
                    continue;
                }
                await Task.Delay(700);
                // Wait for the state this trial needs before the request begins.
                bool ready=false;
                for(long until=Now+30000;!ready && Now<until && !stopped;){
                    Send("reset");
                    if(rehearse && busy)for(int n=0;n<15;n++){Fake();await Task.Delay(20);}
                    else await Task.Delay(busy?300:600);
                    var before=await Input();
                    ready=busy?before[0]>3:before[0]==0;
                }
                if(!ready)continue;
                Send("reset");
                Interlocked.Exchange(ref clicks,0);frozen=thawed=false;
                if(!busy){
                    string ask=kind=="rest"?"Hands off for a moment":kind=="move"?"MOVE THE MOUSE NOW":"TYPE LETTERS NOW";
                    Send("freeze|"+(kind=="rest" || plan.Take(i).Count(x=>x==kind)%2==0?1100:2000)+"|"+ask);
                    if(!await Until(()=>Volatile.Read(ref frozen),4000))continue;
                }
                int begun=++number,queued=++number;
                using var hearing=new CancellationTokenSource();
                live=hearing;
                pendingTurns.Enqueue(("what can you do",null,Now,queued));
                Attach(2);
                long began=Now;
                Run("click Settings",fromMic:true,turn:begun);
                if(rehearse && kind!="rest")_=Task.Run(async()=>{
                    await Task.Delay(busy?0:600);
                    for(int n=0;n<(kind=="pause"?6:busy?50:5);n++){Fake();await Task.Delay(20);}
                });
                bool Done()=>session==null && pendingTurns.Count==0 && (Reached(begun,"input takeover") || Reached(queued,"end") || Reached(begun,"end"));
                string first="";
                bool finished=await Until(()=>{if(session!=null && !Reached(queued,"speech dispatched"))first=Answer.Text;return Done();},15000);
                string[] trace;lock(turnLog)trace=turnLog.Where(x=>x.Contains("ms "+begun+" ")).Select(x=>x[(x.IndexOf("ms "+begun)+10)..]).ToArray();
                long ended=Now;
                string shown=Answer.Text;
                if(!busy)await Until(()=>Volatile.Read(ref thawed),4000);
                await Task.Delay(400); // A late click or follow-up would arrive here.
                bool follow=Reached(queued,"speech dispatched");
                var input=await Input();
                int received=Volatile.Read(ref clicks);
                live=null;ResetTurns();EndTurn();
                if(stopped)break;
                bool competing=input[0]>0 && (busy || input[1]<ended);
                string verdict=kind=="rest"
                    ?input[0]>0?"RETRY":finished && received==1 && follow?"PASS":"FAIL"
                    // The app may act once input has been quiet for 150 ms. That is a pause
                    // by the person, not a missed takeover, so it proves nothing here.
                    :!competing?"RETRY":busy && received==1 && Volatile.Read(ref still)>=150?kind=="pause"?"PASS":"PAUSED"
                    :kind=="pause"?"FAIL"
                    :finished && received==0 && !follow?"PASS":"FAIL";
                Log(verdict+" "+JsonSerializer.Serialize(new{trial=i+1,kind,received,follow,inputs=input[0],still_ms=received>0?still:-1,
                    elapsed_ms=kind=="rest"?ended-began:busy?ended-began:ended-input[1],first,trace,shown}));
                if(verdict is "RETRY" or "PAUSED"){retried++;continue;}
                attempts=0;i++;
                if(verdict=="PASS")passed++;else failed++;
            }
            bool all=!stopped && failed==0 && passed==plan.Count;
            Log((all?"PASS takeover":"END takeover")+$" passed={passed} failed={failed} retried={retried} planned={plan.Count} stopped={(stopped?reason??"exited":"no")}");
            Send("text|Finished. Thank you. This window closes itself.");
            if(!rehearse && !stopped)await Task.Delay(3000);
        }catch(Exception e){Log("FAIL "+e);}
        finally{
            Send("quit");
            if(!target.WaitForExit(5000))target.Kill();
            Close();
        }
    }
}
