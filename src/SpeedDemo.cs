using System;using System.Collections.Generic;using System.Diagnostics;using System.Drawing;using System.IO;using System.Linq;using System.Threading;using System.Threading.Tasks;using System.Windows.Media;using System.Windows.Threading;using F=System.Windows.Forms;
namespace DrewOrbit;
// Test only. How soon the bar shows that it took a request, and how soon a press shows its mark.
public partial class Popup{
 [System.Runtime.InteropServices.DllImport("user32.dll",EntryPoint="SystemParametersInfoW")]static extern bool SpeedMotion(uint a,uint b,nint c,uint d);
 async void SpeedDemo(){
  SpeedMotion(0x1043,0,1,2);
  using var log=new StreamWriter(Environment.GetEnvironmentVariable("SPEEDDEMO")!){AutoFlush=true};void Say(string s)=>log.WriteLine(s);
  var clock=Stopwatch.StartNew();double T()=>clock.Elapsed.TotalMilliseconds;
  async Task<bool> Until(Func<bool> done,int most){double to=T()+most;while(!done() && T()<to)await Task.Delay(15);return done();}
  try{
   using var back=new F.Form{Text="Speed board",FormBorderStyle=F.FormBorderStyle.None,StartPosition=F.FormStartPosition.Manual,Bounds=new(0,120,1024,560),BackColor=System.Drawing.Color.FromArgb(150,170,190),ShowInTaskbar=false};back.Show();
   await Task.Delay(4000);SetMini(true);await Until(()=>setupTitle==null,20000);setupTitle=null;FollowWindowsMotion.IsChecked=false;
   var first=new List<double>();var stalls=new List<double>();
   foreach(int round in new[]{0,1,2})foreach(string q in new[]{"open notepad","what time is it","scroll down","set the volume to 20","open calculator and open paint","open settings"}){
    await Until(()=>session==null && mode is 0 or 1,20000);story.Clear();setupTitle=null;RefreshPill();await Task.Delay(700);
    string old=PillTitle.Text;double sign=double.NaN,worst=0,begin=0;bool beat=true;
    // A frame after the words changed is a frame with the new words in it.
    EventHandler frame=(_,_)=>{if(double.IsNaN(sign) && PillTitle.Text!=old && PillTitle.Text!="Listening")sign=T()-begin;};CompositionTarget.Rendering+=frame;
    var pulse=Task.Run(async()=>{while(Volatile.Read(ref beat)){double at=T();await Dispatcher.InvokeAsync(()=>{},DispatcherPriority.Render);double late=T()-at;if(late>worst)worst=late;await Task.Delay(5);}});
    begin=T();Run(q);double block=T()-begin;
    await Until(()=>!double.IsNaN(sign),6000);string title=PillTitle.Text;await Until(()=>session==null,8000);
    Volatile.Write(ref beat,false);await pulse;CompositionTarget.Rendering-=frame;first.Add(double.IsNaN(sign)?6000:sign);stalls.Add(worst);
    Say($"request {round} \"{q}\": sign after {sign:0} ms (\"{title}\"), the first step kept the window for {block:0} ms, longest stall {worst:0} ms");
    EndTurn();
   }
   first.Sort();Say($"SIGN median {first[first.Count/2]:0} ms, 9 of 10 within {first[(int)(first.Count*.9)]:0} ms, slowest {first[^1]:0} ms");stalls.Sort();Say($"STALL median {stalls[stalls.Count/2]:0} ms, slowest {stalls[^1]:0} ms");
   foreach(var p in Process.GetProcesses())if(p.ProcessName is "notepad" or "CalculatorApp" or "win32calc" or "calc" or "mspaint" or "SystemSettings")try{p.Kill();}catch{}
   back.BringToFront();story.Clear();floating?.Drop();await Task.Delay(1500);
   foreach(int busy in new[]{0,60,150,300}){var marks=new List<double>();int shown=0;double tail=0;int tails=0;
    for(int i=0;i<8;i++){
     var thing=new Rectangle(120+90*i,250+(i%3)*110,80,28);await Until(()=>actions?.Lit!=true,4000);await Task.Delay(300);double arrived=double.NaN,lit=double.NaN,dots=double.NaN,start=0;
     var old=Desktop.PointerFeedback;Desktop.PointerFeedback=(p,end,t)=>{if(end && double.IsNaN(arrived)){if(busy>0){using var began=new ManualResetEventSlim();Dispatcher.InvokeAsync(()=>{began.Set();System.Threading.Thread.Sleep(busy);},DispatcherPriority.Send);began.Wait(1000);}arrived=T();}old?.Invoke(p,end,t);};
     double done=0;var press=Task.Run(()=>{start=T();Desktop.AnnounceIndependent(new(thing.X+40,thing.Y+14),default,()=>{},new System.Windows.Rect(thing.X,thing.Y,thing.Width,thing.Height));done=T();});
     var watch=Task.Run(()=>{double to=T()+4000;while(T()<to && double.IsNaN(lit)){if(double.IsNaN(dots) && actions?.Dots>0)dots=T();if(actions?.Lit==true)lit=T();System.Threading.Thread.Sleep(1);}});
     try{await press;}catch(Exception e){Say("press: "+e.Message);}await watch;Desktop.PointerFeedback=old;
     if(!double.IsNaN(lit)){shown++;marks.Add(lit-arrived);}if(!double.IsNaN(dots)){tails++;tail+=dots-start;}
    }
    marks.Sort();Say($"MARK busy {busy} ms: shown {shown} of 8, after the pointer arrived median {(shown==0?double.NaN:marks[shown/2]):0} ms, slowest {(shown==0?double.NaN:marks[^1]):0} ms; dots behind the pointer {tails} of 8, {tail/Math.Max(1,tails):0} ms after the start");
   }
   // The first exact words wait for the answer whether the keyboard is in a password field.
   var ready=typeof(Popup).GetMethod("BarReady",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic);
   using(var pad=Process.Start("notepad")!){await Task.Delay(2500);var waits=new List<double>();
    for(int i=0;i<12;i++){story.Clear();secretAt=0;lastHeard="";mode=1;RefreshPill();await Task.Delay(1000);ready?.Invoke(this,[1000+i]);await Task.Delay(400);double t=T();BarHears("open the garden list",true);while(PillTitle.Text!="open the garden list" && T()<t+1500)await Task.Delay(1);waits.Add(T()-t);}
    waits.Sort();Say($"FIRST WORDS wait for the keyboard check: median {waits[6]:0} ms, slowest {waits[^1]:0} ms, asked early: {ready!=null}");mode=0;RefreshPill();try{pad.Kill();}catch{}}
   Say("animations off: "+ReducedMotion);Say("DONE");
  }catch(Exception e){Say("FAILED: "+e);}
  Process.GetCurrentProcess().Kill();
 }
}
