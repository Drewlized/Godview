using System;using System.Collections.Generic;using System.Diagnostics;using System.Drawing;using System.Drawing.Imaging;using System.IO;using System.Linq;using System.Runtime.InteropServices;using System.Text.RegularExpressions;using System.Threading;using System.Threading.Tasks;
using F=System.Windows.Forms;
namespace DrewOrbit;
// Test only. Shows the display part of real steps, takes pictures and measures.
public partial class Popup{
 [DllImport("user32.dll",EntryPoint="WindowFromPoint")]static extern nint DemoAt(Point p);[DllImport("user32.dll",EntryPoint="GetForegroundWindow")]static extern nint DemoFront();[DllImport("user32.dll",EntryPoint="GetAncestor")]static extern nint DemoRoot(nint h,uint f);
 [DllImport("user32.dll",EntryPoint="GetClassNameW",CharSet=CharSet.Unicode)]static extern int DemoClass(nint h,System.Text.StringBuilder s,int n);[DllImport("user32.dll",EntryPoint="GetWindowThreadProcessId")]static extern uint DemoPid(nint h,out uint p);
 delegate bool DemoEach(nint h,nint l);[DllImport("user32.dll",EntryPoint="EnumWindows")]static extern bool DemoEnum(DemoEach f,nint l);[DllImport("user32.dll",EntryPoint="IsWindowVisible")]static extern bool DemoVisible(nint h);[DllImport("user32.dll",EntryPoint="ShowWindow")]static extern bool DemoShow(nint h,int n);static string DemoClass2(nint h){var c=new System.Text.StringBuilder(200);DemoClass(h,c,200);return c.ToString();}
 static string DemoWho(nint h){var c=new System.Text.StringBuilder(200);DemoClass(h,c,200);DemoPid(h,out uint p);string n="?";try{n=Process.GetProcessById((int)p).ProcessName;}catch{}var f=F.Control.FromHandle(h);return $"{c} of {n} {f?.GetType().Name} \"{Desktop.Name(h)}\"";}
 async void ActionDemo(){
  string dir=Environment.GetEnvironmentVariable("VISDEMO")!;var log=new StreamWriter(Path.Combine(dir,"log.txt")){AutoFlush=true};int bad=0;
  void Say(string s){lock(log)log.WriteLine(s);}void Check(bool ok,string what){if(!ok)bad++;Say((ok?"ok   ":"FAIL ")+what);}
  string phase="idle";_=Task.Run(async()=>{while(true){var w=Stopwatch.StartNew();await Dispatcher.InvokeAsync(()=>{});if(w.ElapsedMilliseconds>250)Say($"  stall {w.ElapsedMilliseconds} ms in {phase}");await Task.Delay(20);}});
  try{
   await Task.Delay(4000);SetMini(true);await Task.Delay(500);bool wine=Environment.GetEnvironmentVariable("WINEPREFIX")!=null;if(wine)LabelSurface.Hide17=0;uint hide=LabelSurface.Hide17;
   var area=new Rectangle(60,230,860,430);var shade=Color.FromArgb(243,245,248);
   using var back=new F.Form{FormBorderStyle=F.FormBorderStyle.None,StartPosition=F.FormStartPosition.Manual,Bounds=area,TopMost=true,BackColor=shade,ShowInTaskbar=false,Text="Action demo"};
   var button=new F.Button{Text="Export",Bounds=new(620,300,120,36)};back.Controls.Add(button);
   var other=new F.TextBox{Text="A field",Bounds=new(80,60,240,30)};back.Controls.Add(other);
   var half=new F.Panel{BackColor=Color.FromArgb(24,26,32),Bounds=new(400,0,460,200)};var late=new F.Button{Text="Play",ForeColor=Color.White,Bounds=new(300,80,90,40)};half.Controls.Add(late);back.Controls.Add(half);
   phase="alone";await Task.Delay(500);phase="form";LabelSurface.Reduced=false;Say("windows shows movement: "+System.Windows.SystemParameters.ClientAreaAnimation);
   using var wall=new F.Form{FormBorderStyle=F.FormBorderStyle.None,StartPosition=F.FormStartPosition.Manual,Bounds=F.Screen.PrimaryScreen!.Bounds,TopMost=true,BackColor=Color.FromArgb(214,222,230),ShowInTaskbar=false,Text="Wall"};wall.Show();
   back.Show();back.Activate();Topmost=false;Topmost=true;await Task.Delay(800);phase="ways";await Task.Delay(500);nint own=back.Handle;
   Rectangle On(F.Control c)=>c.RectangleToScreen(c.ClientRectangle);Point Mid(Rectangle r)=>new(r.X+r.Width/2,r.Y+r.Height/2);
   Bitmap Grab(){var b=new Bitmap(area.Width,area.Height,PixelFormat.Format32bppRgb);using var g=Graphics.FromImage(b);g.CopyFromScreen(area.Location,Point.Empty,area.Size);return b;}
   static int Diff(Bitmap a,Bitmap b,Rectangle? only=null){int n=0;var r=only??new(0,0,a.Width,a.Height);var da=a.LockBits(r,ImageLockMode.ReadOnly,PixelFormat.Format32bppRgb);var db=b.LockBits(r,ImageLockMode.ReadOnly,PixelFormat.Format32bppRgb);
    try{var x=new int[da.Stride/4*r.Height];var z=new int[x.Length];Marshal.Copy(da.Scan0,x,0,x.Length);Marshal.Copy(db.Scan0,z,0,z.Length);for(int i=0;i<x.Length;i++)if(((x[i]^z[i])&0xFFFFFF)!=0)n++;return n;}finally{a.UnlockBits(da);b.UnlockBits(db);}}
   Task Go(Rectangle to)=>Task.Run(()=>Desktop.AnnounceIndependent(Mid(to),default,null,new System.Windows.Rect(to.X,to.Y,to.Width,to.Height)));
   Desktop.Pace=PointerPace.Normal;
   await Go(On(other));await Task.Delay(1300);
   var plain=Grab();
   // Not in Godview's own pictures.
   var front=DemoFront();int worst=0,shots=0,most=0,lit=0;bool through=true,kept=true;
   foreach(var to in new[]{On(button),On(late),On(other)}){
    var go=Go(to);long end=long.MaxValue;
    while(Environment.TickCount64<end){
     if(go.IsCompleted && end==long.MaxValue)end=Environment.TickCount64+500;
     using var now=await Task.Run(Grab);worst=Math.Max(worst,await Task.Run(()=>Diff(plain,now)));shots++;most=Math.Max(most,actions?.Dots??0);if(actions?.Lit==true)lit++;
     foreach(var p in new[]{Mid(to),new Point(to.X-5,to.Y+10),new Point(to.X+20,to.Y-5)})through&=DemoRoot(DemoAt(p),2)==own;
     if(DemoFront()!=front){if(kept)Say("front changed from "+(front==own?"demo":front==new System.Windows.Interop.WindowInteropHelper(this).Handle?"bar":"other")+" to "+(DemoFront()==own?"demo":DemoFront()==0?"none":DemoWho(DemoFront())));kept=false;}await Task.Delay(10);
    }
   }
   Say($"pictures {shots}, most dots {most}, with light {lit}, changed pixels {worst}");
   Check(most>=4 && lit>3,"dots and light were on the screen");
   if(Environment.GetEnvironmentVariable("WINEPREFIX")==null)Check(worst==0,"never in Godview's own pictures");
   Check(through,"a click finds the window behind, on the target and on the outline");Check(kept,"the front window stays in front");
   await Task.Delay(1500);Check(actions?.Lit==false && actions.Dots==0 && !actions.Running,"everything is gone and no timer runs");
   phase="pictures";// Pictures for people.
   LabelSurface.Hide17=0;int pic=0;
   foreach(var to in new[]{On(button),On(late),On(other)}){
    var go=Go(to);long begun=Environment.TickCount64;long end=long.MaxValue;
    while(Environment.TickCount64<end){
     if(go.IsCompleted && end==long.MaxValue)end=Environment.TickCount64+850;
     using var now=await Task.Run(Grab);
     var inner=to;inner.Offset(-area.X,-area.Y);inner.Inflate(-3,-3);
     string file=Path.Combine(dir,$"way{pic++:000}-{Environment.TickCount64-begun}.png");await Task.Run(()=>now.Save(file));await Task.Delay(45);
    }
   }
   actions?.End();LabelSurface.Hide17=hide;await Task.Delay(1500);
   // Time of a step, with and without.
   var show=Desktop.ShowAction;var with=new List<double>();var without=new List<double>();ActionShow.Costs.Clear();
   for(int i=0;i<12;i++){
    Desktop.ShowAction=i%2==0?show:null;var to=i%4<2?On(button):On(late);await Go(i%4<2?On(late):On(button));await Task.Delay(60);
    var w=Stopwatch.StartNew();await Task.Run(()=>Desktop.AnnounceIndependent(Mid(to),default,null,new System.Windows.Rect(to.X,to.Y,to.Width,to.Height)));(i%2==0?with:without).Add(w.Elapsed.TotalMilliseconds);await Task.Delay(100);
   }
   Desktop.ShowAction=show;with.Sort();without.Sort();
   Say($"way to the target: with {with[3]:0.0} ms, without {without[3]:0.0} ms");Check(with[3]-without[3]<12,"a step takes as long as before");
   var costs=ActionShow.Costs.OrderBy(x=>x).ToArray();Say($"drawing: {costs.Length} times, half under {costs[costs.Length/2]:0.00} ms, 95% under {costs[costs.Length*95/100]:0.00} ms, most {costs[^1]:0.0} ms");
   Check(costs[costs.Length/2]<2,"drawing is light");
   async Task<double> Busy(bool on){
    double all=0;var me=Process.GetCurrentProcess();me.Refresh();var c=me.TotalProcessorTime;var w=Stopwatch.StartNew();
    Desktop.ShowAction=on?show:null;var notes=on?show:null;int k=0;
    if(on)notes!(new(ActionKind.DragStart,Mid(On(other))));
    while(w.ElapsedMilliseconds<3000){k++;double a=k*.05;notes?.Invoke(new(ActionKind.DragMove,new(area.X+430+(int)(250*Math.Cos(a)),area.Y+210+(int)(120*Math.Sin(a)))));await Task.Delay(8);}
    if(on)notes!(new(ActionKind.DragEnd,Mid(On(button)),On(button)));
    me.Refresh();all=(me.TotalProcessorTime-c).TotalMilliseconds/w.Elapsed.TotalMilliseconds*100;return all;
   }
   double none=await Busy(false),drag=await Busy(true);Say($"processor, of one core: a 3 s drag {drag:0}% , the same without {none:0}%");
   await Task.Delay(1200);Check(actions?.Dots==0 && !actions.Running,"after a drag everything is gone");
   // A canceled way shows no light.
   using(var stop=new CancellationTokenSource()){var to=On(other);var go=Task.Run(()=>{try{Desktop.AnnounceIndependent(Mid(to),stop.Token,null,new System.Windows.Rect(to.X,to.Y,to.Width,to.Height));}catch(OperationCanceledException){}});await Task.Delay(120);stop.Cancel();await go;bool any=false;for(int i=0;i<30;i++){any|=actions?.Lit==true;await Task.Delay(15);}Check(!any,"a stopped step lights nothing");}
   // Words beside the bar.
   LabelSurface.Hide17=0;var bar=Desktop.ReplyBoxOf(new System.Windows.Interop.WindowInteropHelper(this).Handle)??default;if(MiniBar.IsVisible){var u=MiniBar.PointToScreen(new(0,0));var v=MiniBar.PointToScreen(new(MiniBar.ActualWidth,MiniBar.ActualHeight));bar=Rectangle.FromLTRB((int)u.X,(int)u.Y,(int)v.X,(int)v.Y);}Say("bar "+bar);
   var wide=Rectangle.Intersect(Rectangle.Inflate(bar,300,60),F.Screen.PrimaryScreen!.Bounds);int word=0;
   foreach(var c in Desktop.ReplyCovers())Say($"  other window {c.Bounds} avoid {c.Avoid}");
   DemoEnum((h,_)=>{DemoPid(h,out uint p);if(p!=Environment.ProcessId && DemoVisible(h) && Desktop.Name(h)!="" && DemoClass2(h) is not ("Progman" or "WorkerW" or "Shell_TrayWnd")){Say("  put away: "+DemoWho(h).Split('"')[0]);DemoShow(h,7);}return true;},0);await Task.Delay(700);Say("left to avoid: "+Desktop.ReplyCovers().Count(c=>c.Avoid));
   foreach(string look in new[]{"Trail","Ink"}){
    replyChoice=replyChoice with{Look=look};
    foreach(var (act,value,desc) in new[]{("click","1","Click Button “Export” in Demo"),("type","private words","Type “private words” in Demo"),("scroll","down","Scroll down in Demo")}){
     ShowStep(act,value,desc);
     for(int i=0;i<4;i++){await Task.Delay(i==0?250:330);using var b=new Bitmap(wide.Width,wide.Height,PixelFormat.Format32bppRgb);using(var g=Graphics.FromImage(b))g.CopyFromScreen(wide.Location,Point.Empty,wide.Size);b.Save(Path.Combine(dir,$"word{word++:000}-{look}-{act}.png"));}
     if(stepWords?.Visible!=true)Say($"allowed {FloatAllowed} mini {mini} standby {standby} mode {mode} modal {modal} review {cardReview} avoid {Desktop.ReplyCovers().Count(c=>c.Avoid)}");
     Check(stepWords?.Visible==true && stepWords.Where is {} place && !place.IntersectsWith(bar) && Rectangle.Inflate(bar,40,40).IntersectsWith(place) && !stepWords.Text.Contains("private"),$"{look} {stepWords?.Text}: beside the bar at {stepWords?.Where}");
    }
    await Task.Delay(4500);Check(stepWords?.Visible==false,"the words fade by themselves");
   }
   ShowStep("click","1","Click Button “Export” in Demo",true);await Task.Delay(700);Check(stepWords?.Visible==true && !stepWords.Text.Contains("Export"),"no button name from a private window: "+stepWords?.Text);stepWords?.Clear();await Task.Delay(500);
   {var to=On(other);var go=Go(to);for(int i=0;i<80 && actions?.Lit!=true;i++)await Task.Delay(15);await go;bool shone=actions?.Lit==true;CutReply();Check(shone && actions?.Lit==false && actions.Dots==0 && !actions.Running,"stop clears the light and the dots at once, lit before "+shone);}
   ShowStep("click","1","Click Button “Export” in Demo");await Task.Delay(900);
   if(stepWords?.Where is {} at){Desktop.ShowAction!(new(ActionKind.Glide,Mid(at),at));await Task.Delay(500);Check(stepWords.Visible==false,"words leave when the target is under them");}
   LabelSurface.Hide17=hide;back.Hide();wall.Hide();
   // Real presses in another program.
   if(Environment.GetEnvironmentVariable("WINEPREFIX")==null){
    string marker=Path.Combine(dir,"virtual-pointer-clicked.txt");
    using var target=Process.Start(new ProcessStartInfo(Environment.ProcessPath!,"--virtual-pointer-target"){UseShellExecute=false,WorkingDirectory=dir})!;
    try{
     nint h=0;for(int i=0;i<100 && h==0;i++){await Task.Delay(100);target.Refresh();h=target.MainWindowHandle;}
     var on=new List<double>();var off=new List<double>();int done=0;
     for(int i=0;i<10;i++){
      string sight=await Task.Run(()=>Desktop.Inspect(h));var m=Regex.Match(sight,@"(?m)^(\d+)\s+Button\s+Activate test\b");if(!m.Success){Say("no button: "+sight.Length);break;}
      Desktop.ShowAction=i%2==0?show:null;var w=Stopwatch.StartNew();bool seen=false;
      var act=Task.Run(()=>Desktop.Execute(h,"click",m.Groups[1].Value,0,0,default,true));while(!act.IsCompleted){seen|=actions?.Lit==true;await Task.Delay(5);}await act;(i%2==0?on:off).Add(w.Elapsed.TotalMilliseconds);done++;
      for(int k=0;k<20;k++){seen|=actions?.Lit==true;await Task.Delay(15);}if(i%2==0)Check(seen,"the pressed button lights up "+i);await Task.Delay(900);
     }
     on.Sort();off.Sort();string text=File.Exists(marker)?File.ReadAllText(marker):"";int hits=Regex.Matches(text,"clicked").Count;
     Say($"presses {done}, arrived {hits}, with {(on.Count>0?on[on.Count/2]:0):0} ms, without {(off.Count>0?off[off.Count/2]:0):0} ms");
     Check(done==10 && hits==10,"every press arrived once");
    }finally{try{target.Kill();}catch{}}
   }
  }catch(Exception e){bad++;Say(e.ToString());}
  Say(bad==0?"PASS visible actions":"FAILED "+bad);Say("END");Environment.Exit(0);
 }}
