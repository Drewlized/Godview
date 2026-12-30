using System;using System.Diagnostics;using System.Drawing;using System.IO;using System.Linq;using System.Runtime.InteropServices;using System.Threading.Tasks;using System.Windows.Interop;using F=System.Windows.Forms;
namespace DrewOrbit;
// Test only. Puts a real full-screen window of another program in front and looks at what stays.
public partial class Popup{
 [DllImport("user32.dll",EntryPoint="IsWindowVisible")]static extern bool FilmSeen(nint h);[DllImport("user32.dll",EntryPoint="GetForegroundWindow")]static extern nint FilmFront();[DllImport("user32.dll",EntryPoint="GetWindowThreadProcessId")]static extern uint FilmPid(nint h,out uint p);[DllImport("user32.dll",EntryPoint="GetWindowDisplayAffinity")]static extern bool FilmAffinity(nint h,out uint a);
 delegate bool FilmVisit(nint h,nint l);[DllImport("user32.dll",EntryPoint="EnumWindows")]static extern bool FilmEach(FilmVisit f,nint l);[DllImport("user32.dll",EntryPoint="ShowWindow")]static extern bool FilmShow(nint h,int n);[DllImport("user32.dll",EntryPoint="GetClassNameW",CharSet=CharSet.Unicode)]static extern int FilmName(nint h,System.Text.StringBuilder s,int n);static string FilmClass(nint h){var c=new System.Text.StringBuilder(200);FilmName(h,c,200);return c.ToString();}
 async void FilmDemo(){
  string dir=Environment.GetEnvironmentVariable("FILMDEMO")!;using var log=new StreamWriter(Path.Combine(dir,"log.txt")){AutoFlush=true};int bad=0;
  void Say(string s)=>log.WriteLine(s);void Check(bool ok,string what){if(!ok)bad++;Say((ok?"ok   ":"FAIL ")+what);}
  async Task<long> Until(Func<bool> done,int most){var w=Stopwatch.StartNew();while(!done() && w.ElapsedMilliseconds<most)await Task.Delay(20);return done()?w.ElapsedMilliseconds:-1;}
  try{
   await Task.Delay(4000);
   // The computer's own windows belong to the administrator. Answers keep off those.
   FilmEach((h,_)=>{FilmPid(h,out uint p);if(p!=Environment.ProcessId && FilmSeen(h) && Desktop.Name(h)!="" && FilmClass(h) is not ("Progman" or "WorkerW" or "Shell_TrayWnd"))FilmShow(h,7);return true;},0);await Task.Delay(700);Say("windows to avoid: "+Desktop.ReplyCovers().Count(c=>c.Avoid));SetMini(true);await Task.Delay(1500);
   nint me=new WindowInteropHelper(this).Handle;var screen=F.Screen.PrimaryScreen!.Bounds;
   bool Bar()=>FilmSeen(me);string Pid(nint h){FilmPid(h,out uint p);try{return Process.GetProcessById((int)p).ProcessName;}catch{return "?";}}
   int Seen()=>Desktop.OwnOnTop().Count(w=>w.Box.IntersectsWith(screen));
   int lights=0;void Light(){listeningGlow.Sync(true,true,false,quietDisplays);lights=Desktop.OwnOnTop().Count(w=>w.Wpf && w.Window!=me);}
   Say($"display {screen.Width}x{screen.Height}, films now {films.Now.Length}");
   Check(Bar() && films.Now.Length==0,"the bar is there on the normal desktop");var before=Desktop.ReplyBoxOf(me);
   Light();Check(lights==4,"edge lights on: "+lights);
   // Answers keep off PowerShell itself, so the film runs in a copy with a name of its own.
   string player=Path.Combine(dir,"filmplayer.exe");File.Copy(Path.Combine(Environment.SystemDirectory,@"WindowsPowerShell\v1.0\powershell.exe"),player,true);
   Process Film(string body)=>Process.Start(new ProcessStartInfo(player){ArgumentList={"-NoProfile","-ExecutionPolicy","Bypass","-WindowStyle","Hidden","-Command","Add-Type -AssemblyName System.Windows.Forms,System.Drawing;$f=New-Object Windows.Forms.Form;$f.Text='A film';$f.BackColor='DarkGreen';$f.FormBorderStyle='None';$f.StartPosition='Manual';$f.Bounds=[Windows.Forms.Screen]::PrimaryScreen.Bounds;"+body+"$f.Add_Shown({$f.Activate()});[void]$f.ShowDialog()"},UseShellExecute=false,CreateNoWindow=true})!;
   void End(Process p){try{p.Kill(true);p.WaitForExit(3000);}catch{}}
   FloatReply("An old answer that is still on the screen when the film begins.",true);await Task.Delay(400);Check(floating?.Visible==true,"an answer is up before the film");
   talkedAt=-1;var film=Film("");
   long t=await Until(()=>films.Now.Length>0,15000);long gone=await Until(()=>!Bar(),1500);await Task.Delay(900);Light();
   Check(t>=0 && gone>=0 && !Bar(),$"a film starts: the bar goes, {gone} ms after it was noticed");
   Check(IsVisible,"for the app the bar is still open");Check(lights==0,"no edge lights: "+lights);Check(floating?.Visible!=true,"the old answer is gone");
   Check(Seen()==0,"nothing of Godview is on the film: "+Seen());Check(Pid(FilmFront()).StartsWith("filmplayer",StringComparison.OrdinalIgnoreCase),"the film stays in front: "+Pid(FilmFront()));
   ShowWords("Some words from the film",1);NotHeard(HearReason.Unsure);ShowStep("click","1","Click Button “Export” in Demo");Desktop.ShowAction?.Invoke(new(ActionKind.Glide,new(300,300),new(280,280,60,30)));await Task.Delay(500);
   Check(Seen()==0,"words, reasons, steps and lights stay away: "+Seen());
   var w=Stopwatch.StartNew();TalksNow();Check(Bar(),$"talking brings the bar back at once, {w.ElapsedMilliseconds} ms");Check(Pid(FilmFront()).StartsWith("filmplayer",StringComparison.OrdinalIgnoreCase),"the film keeps the keyboard");
   Check(Desktop.ReplyBoxOf(me)==before,"the same place and size");
   FloatReply("Here is your answer over the film.",true);long up=await Until(()=>floating?.Visible==true,1500);Say("windows to avoid: "+Desktop.ReplyCovers(true).Count(c=>c.Avoid)+", without talking "+Desktop.ReplyCovers().Count(c=>c.Avoid));Check(up>=0,"an answer shows over the film while talking");await Task.Delay(1200);Check(floating?.Visible==true,"and stays while it is read");talkedAt=Now-9000;await Task.Delay(1200);Check(floating?.Visible==true && Bar(),"also after the first moment");floating?.Drop();await Until(()=>floating?.Visible!=true,2000);w.Restart();TalksNow();
   await Task.Delay(1500);Light();Check(Bar() && lights==4,"still there a moment later, with lights: "+lights);
   long back=await Until(()=>!Bar(),12000);Check(back>=0,$"it goes again by itself, {w.ElapsedMilliseconds} ms after talking");
   FloatReply("Too late.",true);await Task.Delay(500);Check(floating?.Visible!=true,"no answer comes up on the film without talking");mode=2;TalksNow();talkedAt=Now-20000;KeepOffFilms();Check(Bar(),"a running request keeps it for a while");talkedAt=Now-61000;KeepOffFilms();Check(!Bar(),"after a minute the film has the display again");mode=0;
   End(film);long home=await Until(Bar,6000);Check(home>=0 && Desktop.ReplyBoxOf(me)==before,$"the film ends: the bar is back after {home} ms, at the same place");Light();Check(lights==4,"the lights too: "+lights);
   var small=Film("$f.Bounds='100,100,800,500';");await Task.Delay(4500);Check(Bar() && films.Now.Length==0,"a normal borderless window changes nothing");End(small);
   var full=Film("$f.FormBorderStyle='Sizable';$f.WindowState='Maximized';");await Task.Delay(4500);Check(Bar() && films.Now.Length==0,"a maximized window changes nothing");End(full);
   string chrome=@"C:\Program Files\Google\Chrome\Application\chrome.exe";
   if(File.Exists(chrome)){var c=Process.Start(new ProcessStartInfo(chrome){ArgumentList={"--user-data-dir="+Path.Combine(dir,"chrome"),"--no-first-run","--no-default-browser-check","--kiosk","about:blank"},UseShellExecute=false})!;
    long seen=await Until(()=>films.Now.Length>0,15000);await Task.Delay(800);Check(seen>=0 && !Bar(),"a full-screen browser counts");TalksNow();FloatReply("An answer over the browser.",true);Check(await Until(()=>floating?.Visible==true,1500)>=0,"an answer shows over a full-screen browser while talking");floating?.Drop();talkedAt=-1;await Task.Delay(900);End(c);foreach(var x in Process.GetProcessesByName("chrome"))End(x);long again=await Until(Bar,6000);Check(again>=0,$"and is over after {again} ms");}
   var d=F.Screen.AllScreens.Select(s=>s.Bounds).ToArray();var speed=Stopwatch.StartNew();for(int i=0;i<200;i++)Desktop.FullScreens(d);Say($"one look takes {speed.Elapsed.TotalMilliseconds/200:0.00} ms");Check(speed.ElapsedMilliseconds/200<20,"looking is light");
   Say(bad==0?"PASS full screen":"FAILED: "+bad);
  }catch(Exception e){Say("FAILED: "+e);}
  Process.GetCurrentProcess().Kill();
 }
}
